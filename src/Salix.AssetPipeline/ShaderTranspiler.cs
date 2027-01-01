using System.Runtime.InteropServices;
using Silk.NET.SPIRV;
using Silk.NET.SPIRV.Cross;

namespace Salix.AssetPipeline;

internal sealed class ShaderBindings
{
    internal Dictionary<string, uint> Blocks { get; } = new(StringComparer.Ordinal);
    internal Dictionary<string, (uint Texture, uint Sampler)> Samplers { get; } = new(StringComparer.Ordinal);
}

internal sealed unsafe class ShaderTranspiler : SpirvStage
{
    private sealed class ProgramInterface
    {
        internal Dictionary<uint, (Basetype Type, uint Width, uint Rows, uint Columns, uint Interpolation)> Outputs { get; } = [];
        internal ShaderBindings Bindings { get; } = new();
    }

    private ShaderTranspiler(SpirvModule module, ShaderTarget target)
        : base(module, target == ShaderTarget.Hlsl50 ? Backend.Hlsl : Backend.Glsl) { }

    internal static (string Vertex, string Fragment, ShaderBindings Bindings) Translate(
        SpirvModule vertex, SpirvModule fragment, ShaderTarget target)
    {
        ProgramInterface shared = new();
        string vs = Compile(vertex, ExecutionModel.Vertex);
        string ps = Compile(fragment, ExecutionModel.Fragment);
        if (target != ShaderTarget.Hlsl50) ShaderCompiler.ValidateGlsl(target, vs, ps);
        return (vs, ps, shared.Bindings);

        string Compile(SpirvModule module, ExecutionModel stage)
        {
            try
            {
                return new ShaderTranspiler(module, target).Compile(target, stage, shared);
            }
            catch (InvalidDataException error)
            {
                throw new InvalidDataException(SR.ShaderTranslationFailed(target, stage.ToString(), error.Message), error);
            }
        }
    }

    private string Compile(ShaderTarget target, ExecutionModel stage, ProgramInterface shared)
    {
        bool vertex = stage == ExecutionModel.Vertex;
        bool glsl = target != ShaderTarget.Hlsl50;
        Configure(target);
        LinkVaryings(shared, vertex, glsl);
        ValidateResources();
        var samplers = glsl ? PrepareBindings(stage) : [];
        if (glsl && vertex) Check(Cross.CompilerAddHeaderLine(_compiler, "#define main salix_InternalVertexMain"));

        byte* source;
        Check(Cross.CompilerCompile(_compiler, &source));
        string text = Marshal.PtrToStringUTF8((nint)source)!;
        if (!glsl) return text;

        foreach (ReflectedResource block in Resources(ResourceType.UniformBuffer))
        {
            string name = Cross.CompilerGetRemappedDeclaredBlockNameS(_compiler, block.Id);
            shared.Bindings.Blocks.Add(name, DecorationValue(block.Id, Decoration.Binding));
        }
        foreach (var (id, texture, sampler) in samplers)
        {
            string name = Cross.CompilerGetNameS(_compiler, id);
            shared.Bindings.Samplers.TryAdd(name, (texture, sampler));
        }
        if (!vertex) return text;

        // Depth is fixed by SPIRV-Cross. The Y direction still depends on the active render target.
        return text + """

            #undef main
            uniform float salix_InternalTargetYSign;
            void main()
            {
                salix_InternalVertexMain();
                gl_Position.y *= salix_InternalTargetYSign;
            }
            """.ReplaceLineEndings("\n");
    }

    private void Configure(ShaderTarget target)
    {
        CompilerOptions* options;
        Check(Cross.CompilerCreateCompilerOptions(_compiler, &options));
        if (target == ShaderTarget.Hlsl50)
        {
            Check(Cross.CompilerOptionsSetUint(options, CompilerOption.HlslShaderModel, 50));
        }
        else
        {
            bool es = target == ShaderTarget.GlslEs300;
            Check(Cross.CompilerOptionsSetUint(options, CompilerOption.GlslVersion, es ? 300u : 330u));
            Check(Cross.CompilerOptionsSetBool(options, CompilerOption.GlslES, es ? (byte)1 : (byte)0));
            Check(Cross.CompilerOptionsSetBool(options, CompilerOption.GlslESDefaultFloatPrecisionHighp, 1));
            Check(Cross.CompilerOptionsSetBool(options, CompilerOption.GlslESDefaultIntPrecisionHighp, 1));
            Check(Cross.CompilerOptionsSetBool(options, CompilerOption.GlslEnable420PackExtension, 0));
            Check(Cross.CompilerOptionsSetBool(options, CompilerOption.GlslSupportNonzeroBaseInstance, 0));
            Check(Cross.CompilerOptionsSetBool(options, CompilerOption.FixupDepthConvention, 1));
        }
        Check(Cross.CompilerInstallCompilerOptions(_compiler, options));
    }

    private void LinkVaryings(ProgramInterface shared, bool vertex, bool glsl)
    {
        foreach (ReflectedResource variable in Resources(vertex ? ResourceType.StageOutput : ResourceType.StageInput))
        {
            uint id = variable.Id;
            uint location = DecorationValue(id, Decoration.Location);
            CrossType* type = Cross.CompilerGetTypeHandle(_compiler, variable.TypeId);
            var signature = (Cross.TypeGetBasetype(type), Cross.TypeGetBitWidth(type), Cross.TypeGetVectorSize(type),
                Cross.TypeGetColumns(type), InterpolationFlags(id));
            bool matches = vertex ? shared.Outputs.TryAdd(location, signature)
                : shared.Outputs.TryGetValue(location, out var output) && output == signature;
            if (!matches || DecorationValue(id, Decoration.Component) != 0 || Cross.TypeGetNumArrayDimensions(type) != 0)
            {
                throw new InvalidDataException(SR.ShaderVaryingMismatch(location));
            }
            // GLSL 330 and ES 300 link varyings by name, not by the source language's semantics.
            if (glsl) Cross.CompilerSetName(_compiler, id, $"salix_v{location}");
        }
    }

    private void ValidateResources()
    {
        HashSet<uint> buffers = [], textures = [], samplers = [];
        foreach (ResourceType kind in BindingKinds)
        {
            foreach (ReflectedResource resource in Resources(kind))
            {
                uint slot = Binding(resource);
                bool unique = kind switch
                {
                    ResourceType.UniformBuffer => buffers.Add(slot),
                    ResourceType.SeparateImage => textures.Add(slot),
                    ResourceType.SeparateSamplers => samplers.Add(slot),
                    ResourceType.SampledImage => textures.Add(slot) && samplers.Add(slot),
                    _ => throw new InvalidDataException(SR.ShaderResourceUnsupported(kind.ToString()))
                };
                if (!unique) throw new InvalidDataException(SR.ShaderBindingDuplicate(kind.ToString(), slot));
            }
        }
    }

    private List<(uint Id, uint Texture, uint Sampler)> PrepareBindings(ExecutionModel stage)
    {
        List<(uint, uint, uint)> samplers = [];
        foreach (ReflectedResource block in Resources(ResourceType.UniformBuffer))
        {
            // Stages can interpret the same bN differently. Give each block its own linked index.
            uint slot = DecorationValue(block.Id, Decoration.Binding);
            Cross.CompilerSetName(_compiler, block.BaseTypeId, $"salix_{stage}Block{slot}");
            Cross.CompilerSetName(_compiler, block.Id, $"salix_{stage}Buffer{slot}");
        }
        foreach (ReflectedResource image in Resources(ResourceType.SampledImage))
        {
            Bind(image.Id, image.Id, image.Id);
        }
        foreach (CombinedImageSampler pair in CombineSamplers())
        {
            Bind(pair.CombinedId, pair.ImageId, pair.SamplerId);
        }
        return samplers;

        void Bind(uint id, uint image, uint sampler)
        {
            uint t = DecorationValue(image, Decoration.Binding);
            uint s = DecorationValue(sampler, Decoration.Binding);
            Cross.CompilerSetName(_compiler, id, $"salix_t{t}_s{s}");
            samplers.Add((id, t, s));
        }
    }
}
