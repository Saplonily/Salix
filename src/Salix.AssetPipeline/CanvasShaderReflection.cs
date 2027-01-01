using Silk.NET.SPIRV;
using Silk.NET.SPIRV.Cross;

namespace Salix.AssetPipeline;

internal sealed class CanvasParameterLayout
{
    internal int BlockSize { get; set; }
    internal List<(string Name, string Type, int Offset)> Parameters { get; } = [];
    internal List<string> Textures { get; } = [];
}

internal sealed unsafe class CanvasShaderReflection
{
    private static readonly Cross Cross = Cross.GetApi();
    private readonly Context* _context;
    private readonly Compiler* _compiler;
    private readonly Resources* _resources;
    private readonly HashSet<string> _names = new(StringComparer.Ordinal);

    internal static CanvasParameterLayout Reflect(ReadOnlySpan<byte> vertex, ReadOnlySpan<byte> fragment)
    {
        Context* context;
        Result result = Cross.ContextCreate(&context);
        if (result != Result.Success)
        {
            throw new InvalidDataException(SR.CanvasShaderReflectionFailed(result.ToString()));
        }
        try
        {
            new CanvasShaderReflection(context, vertex).ValidateInterface(vertex: true);
            CanvasShaderReflection shader = new(context, fragment);
            shader.ValidateInterface(vertex: false);
            CanvasParameterLayout layout = new();
            shader.ReadParameters(layout);
            shader.ReadTextures(layout);
            return layout;
        }
        finally
        {
            Cross.ContextDestroy(context);
        }
    }

    private CanvasShaderReflection(Context* context, ReadOnlySpan<byte> spirv)
    {
        _context = context;
        ParsedIr* ir;
        fixed (byte* bytes = spirv)
        {
            Check(Cross.ContextParseSpirv(context, (uint*)bytes, (nuint)(spirv.Length / 4), &ir));
        }
        Compiler* compiler;
        Check(Cross.ContextCreateCompiler(context, Backend.None, ir, CaptureMode.TakeOwnership, &compiler));
        _compiler = compiler;
        Resources* resources;
        Check(Cross.CompilerCreateShaderResources(compiler, &resources));
        _resources = resources;
    }

    private void ValidateInterface(bool vertex)
    {
        ReadOnlySpan<string> varyings = ["float2", "float4"];
        if (vertex)
        {
            ValidateLocations(ResourceType.StageInput, ["float2", "float2", "float4"]);
            ValidateLocations(ResourceType.StageOutput, varyings);
            if (!Builtins(BuiltinResourceType.StageInput).IsEmpty ||
                Builtins(BuiltinResourceType.StageOutput) is not [{ Builtin: BuiltIn.Position }])
            {
                throw new InvalidDataException(SR.CanvasShaderVertexPosition);
            }
        }
        else
        {
            ValidateLocations(ResourceType.StageInput, varyings);
            ValidateLocations(ResourceType.StageOutput, ["float4"]);
            if (Builtins(BuiltinResourceType.StageInput) is not ([] or [{ Builtin: BuiltIn.FragCoord }]) ||
                !Builtins(BuiltinResourceType.StageOutput).IsEmpty)
            {
                throw new InvalidDataException(SR.CanvasShaderFragmentBuiltins);
            }
        }

        foreach (ResourceType type in Enum.GetValues<ResourceType>())
        {
            // RayQuery is a local type, not an enumerable resource list in SPIRV-Cross.
            if (type is ResourceType.Unknown or ResourceType.IntMax or ResourceType.RayQuery or ResourceType.StageInput or ResourceType.StageOutput ||
                !vertex && type is ResourceType.UniformBuffer or ResourceType.SeparateImage or ResourceType.SeparateSamplers)
            {
                continue;
            }
            if (!Resources(type).IsEmpty)
            {
                throw new InvalidDataException(SR.CanvasShaderUnsupportedResource(vertex ? "Vertex" : "Fragment", type.ToString()));
            }
        }
    }

    private void ValidateLocations(ResourceType kind, ReadOnlySpan<string> expected)
    {
        ReadOnlySpan<ReflectedResource> variables = Resources(kind);
        int used = 0;
        foreach (ReflectedResource variable in variables)
        {
            uint location = DecorationValue(variable.Id, Decoration.Location);
            if (location >= expected.Length || (used & (1 << (int)location)) != 0 ||
                NumericType(variable.TypeId) != expected[(int)location] ||
                DecorationValue(variable.Id, Decoration.Component) != 0 || DecorationValue(variable.Id, Decoration.Index) != 0 ||
                Cross.CompilerHasDecoration(_compiler, variable.Id, Decoration.Flat) != 0 ||
                Cross.CompilerHasDecoration(_compiler, variable.Id, Decoration.NoPerspective) != 0 ||
                Cross.CompilerHasDecoration(_compiler, variable.Id, Decoration.Centroid) != 0 ||
                Cross.CompilerHasDecoration(_compiler, variable.Id, Decoration.Sample) != 0)
            {
                throw new InvalidDataException(SR.CanvasShaderInterfaceInvalid(kind.ToString(), string.Join(", ", expected)));
            }
            used |= 1 << (int)location;
        }
        // DXC eliminates unused inputs, but outputs must expose the complete sprite interface.
        if (kind == ResourceType.StageOutput && variables.Length != expected.Length)
        {
            throw new InvalidDataException(SR.CanvasShaderInterfaceInvalid(kind.ToString(), string.Join(", ", expected)));
        }
    }

    private void ReadParameters(CanvasParameterLayout layout)
    {
        ReadOnlySpan<ReflectedResource> buffers = Resources(ResourceType.UniformBuffer);
        if (buffers.IsEmpty)
        {
            return;
        }
        if (buffers.Length != 1 || Binding(buffers[0]) != 0)
        {
            throw new InvalidDataException(SR.CanvasShaderBufferInvalid);
        }
        uint id = buffers[0].BaseTypeId;
        CrossType* block = Cross.CompilerGetTypeHandle(_compiler, id);
        nuint size;
        Check(Cross.CompilerGetDeclaredStructSize(_compiler, block, &size));
        if (size > 16 * 1024)
        {
            throw new InvalidDataException(SR.CanvasShaderBufferInvalid);
        }
        layout.BlockSize = ((int)size + 15) & ~15;
        uint count = Cross.TypeGetNumMemberTypes(block);
        for (uint index = 0; index < count; index++)
        {
            string name = ParameterName(Cross.CompilerGetMemberNameS(_compiler, id, index));
            string type = NumericType(Cross.TypeGetMemberType(block, index))
                ?? throw new InvalidDataException(SR.CanvasShaderParameterInvalid(name));
            uint offset;
            Check(Cross.CompilerTypeStructMemberOffset(_compiler, block, index, &offset));
            layout.Parameters.Add((name, type, (int)offset));
        }
    }

    private void ReadTextures(CanvasParameterLayout layout)
    {
        Dictionary<uint, string> images = [];
        HashSet<uint> samplers = [];
        foreach (ReflectedResource image in Resources(ResourceType.SeparateImage))
        {
            uint slot = Binding(image);
            CrossType* type = Cross.CompilerGetTypeHandle(_compiler, image.TypeId);
            if (slot > 15 || Cross.TypeGetImageDimension(type) != Dim.Dim2D || Cross.TypeGetImageArrayed(type) != 0 ||
                Cross.TypeGetImageMultisampled(type) != 0 || Cross.TypeGetImageIsDepth(type) != 0 ||
                NumericType(Cross.TypeGetImageSampledType(type)) != "float" ||
                !images.TryAdd(slot, Cross.CompilerGetNameS(_compiler, image.Id)))
            {
                throw new InvalidDataException(SR.CanvasShaderTexturesInvalid);
            }
        }
        foreach (ReflectedResource sampler in Resources(ResourceType.SeparateSamplers))
        {
            if (!samplers.Add(Binding(sampler)) ||
                Cross.CompilerGetDecorationStringS(_compiler, sampler.Id, Decoration.UserTypeGoogle) != "samplerstate")
            {
                throw new InvalidDataException(SR.CanvasShaderTexturesInvalid);
            }
        }
        if (!samplers.SetEquals(images.Keys))
        {
            throw new InvalidDataException(SR.CanvasShaderTexturesInvalid);
        }
        images.Remove(0);
        for (uint slot = 1; slot <= images.Count; slot++)
        {
            if (!images.TryGetValue(slot, out string? name))
            {
                throw new InvalidDataException(SR.CanvasShaderTexturesInvalid);
            }
            layout.Textures.Add(ParameterName(name));
        }

        // Matching declarations do not guarantee the shader actually samples tN with sN.
        Check(Cross.CompilerBuildCombinedImageSamplers(_compiler));
        CombinedImageSampler* pairs;
        nuint count;
        Check(Cross.CompilerGetCombinedImageSamplers(_compiler, &pairs, &count));
        for (nuint i = 0; i < count; i++)
        {
            if (DecorationValue(pairs[i].ImageId, Decoration.Binding) != DecorationValue(pairs[i].SamplerId, Decoration.Binding))
            {
                throw new InvalidDataException(SR.CanvasShaderTexturesInvalid);
            }
        }
    }

    private string ParameterName(string name)
    {
        if (string.IsNullOrEmpty(name) || !_names.Add(name))
        {
            throw new InvalidDataException(SR.CanvasShaderNameInvalid(name));
        }
        return name;
    }

    private uint Binding(ReflectedResource resource)
    {
        if (DecorationValue(resource.Id, Decoration.DescriptorSet) != 0 ||
            Cross.TypeGetNumArrayDimensions(Cross.CompilerGetTypeHandle(_compiler, resource.TypeId)) != 0)
        {
            throw new InvalidDataException(SR.CanvasShaderBindingInvalid(Cross.CompilerGetNameS(_compiler, resource.Id)));
        }
        return DecorationValue(resource.Id, Decoration.Binding);
    }

    private string? NumericType(uint id)
    {
        CrossType* type = Cross.CompilerGetTypeHandle(_compiler, id);
        if (Cross.TypeGetNumArrayDimensions(type) != 0 || Cross.TypeGetColumns(type) != 1)
        {
            return null;
        }
        return (Cross.TypeGetBasetype(type), Cross.TypeGetVectorSize(type)) switch
        {
            (Basetype.Int32, 1) => "int",
            (Basetype.FP32, 1) => "float",
            (Basetype.FP32, 2) => "float2",
            (Basetype.FP32, 3) => "float3",
            (Basetype.FP32, 4) => "float4",
            _ => null
        };
    }

    private uint DecorationValue(uint id, Decoration decoration) => Cross.CompilerGetDecoration(_compiler, id, decoration);

    private ReadOnlySpan<ReflectedResource> Resources(ResourceType type)
    {
        ReflectedResource* resources;
        nuint count;
        Check(Cross.ResourcesGetResourceListForType(_resources, type, &resources, &count));
        return new ReadOnlySpan<ReflectedResource>(resources, (int)count);
    }

    private ReadOnlySpan<ReflectedBuiltinResource> Builtins(BuiltinResourceType type)
    {
        ReflectedBuiltinResource* resources;
        nuint count;
        Check(Cross.ResourcesGetBuiltinResourceListForType(_resources, type, &resources, &count));
        return new ReadOnlySpan<ReflectedBuiltinResource>(resources, (int)count);
    }

    private void Check(Result result)
    {
        if (result != Result.Success)
        {
            throw new InvalidDataException(SR.CanvasShaderReflectionFailed(Cross.ContextGetLastErrorStringS(_context)));
        }
    }
}
