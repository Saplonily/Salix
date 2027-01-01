using Silk.NET.SPIRV;
using Silk.NET.SPIRV.Cross;

namespace Salix.AssetPipeline;

internal sealed unsafe class SpirvModule : IDisposable
{
    internal static readonly Cross Api = Cross.GetApi();
    private readonly Context* _context;
    private readonly ParsedIr* _ir;

    internal SpirvModule(ReadOnlySpan<byte> spirv)
    {
        Context* context;
        Result result = Api.ContextCreate(&context);
        if (result != Result.Success) throw new InvalidDataException(SR.SpirvFailed(result.ToString()));
        _context = context;
        try
        {
            ParsedIr* ir;
            fixed (byte* bytes = spirv)
            {
                Check(Api.ContextParseSpirv(context, (uint*)bytes, (nuint)(spirv.Length / 4), &ir));
            }
            _ir = ir;
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    internal Compiler* CreateCompiler(Backend backend)
    {
        // Reflection and each target mutate names and combined samplers independently.
        Compiler* compiler;
        Check(Api.ContextCreateCompiler(_context, backend, _ir, CaptureMode.Copy, &compiler));
        return compiler;
    }

    internal void Check(Result result)
    {
        if (result != Result.Success)
        {
            throw new InvalidDataException(SR.SpirvFailed(Api.ContextGetLastErrorStringS(_context)));
        }
    }

    public void Dispose() => Api.ContextDestroy(_context);
}

internal abstract unsafe class SpirvStage
{
    protected static readonly Cross Cross = SpirvModule.Api;
    // RayQuery is a local type, not an enumerable resource list in SPIRV-Cross.
    protected static readonly ResourceType[] BindingKinds = Enum.GetValues<ResourceType>().Where(kind => kind is not
        (ResourceType.Unknown or ResourceType.IntMax or ResourceType.RayQuery or ResourceType.StageInput or ResourceType.StageOutput)).ToArray();
    protected readonly Compiler* _compiler;
    private readonly SpirvModule _module;
    private readonly Resources* _resources;

    protected SpirvStage(SpirvModule module, Backend backend)
    {
        _module = module;
        _compiler = module.CreateCompiler(backend);
        Resources* resources;
        Check(Cross.CompilerCreateShaderResources(_compiler, &resources));
        _resources = resources;
    }

    protected void Check(Result result) => _module.Check(result);

    protected uint DecorationValue(uint id, Decoration decoration) => Cross.CompilerGetDecoration(_compiler, id, decoration);

    protected uint InterpolationFlags(uint id) => (uint)(Cross.CompilerHasDecoration(_compiler, id, Decoration.Flat) |
        Cross.CompilerHasDecoration(_compiler, id, Decoration.NoPerspective) << 1 |
        Cross.CompilerHasDecoration(_compiler, id, Decoration.Centroid) << 2 |
        Cross.CompilerHasDecoration(_compiler, id, Decoration.Sample) << 3);

    protected uint Binding(ReflectedResource resource)
    {
        if (DecorationValue(resource.Id, Decoration.DescriptorSet) != 0 ||
            Cross.TypeGetNumArrayDimensions(Cross.CompilerGetTypeHandle(_compiler, resource.TypeId)) != 0)
        {
            throw new InvalidDataException(SR.ShaderBindingInvalid(Cross.CompilerGetNameS(_compiler, resource.Id)));
        }
        return DecorationValue(resource.Id, Decoration.Binding);
    }

    protected ReadOnlySpan<ReflectedResource> Resources(ResourceType type)
    {
        ReflectedResource* resources;
        nuint count;
        Check(Cross.ResourcesGetResourceListForType(_resources, type, &resources, &count));
        return new ReadOnlySpan<ReflectedResource>(resources, (int)count);
    }

    protected ReadOnlySpan<ReflectedBuiltinResource> Builtins(BuiltinResourceType type)
    {
        ReflectedBuiltinResource* resources;
        nuint count;
        Check(Cross.ResourcesGetBuiltinResourceListForType(_resources, type, &resources, &count));
        return new ReadOnlySpan<ReflectedBuiltinResource>(resources, (int)count);
    }

    protected ReadOnlySpan<CombinedImageSampler> CombineSamplers()
    {
        Check(Cross.CompilerBuildCombinedImageSamplers(_compiler));
        CombinedImageSampler* pairs;
        nuint count;
        Check(Cross.CompilerGetCombinedImageSamplers(_compiler, &pairs, &count));
        return new ReadOnlySpan<CombinedImageSampler>(pairs, (int)count);
    }
}
