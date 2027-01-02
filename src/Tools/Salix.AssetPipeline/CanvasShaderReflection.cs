using Silk.NET.SPIRV;
using Silk.NET.SPIRV.Cross;

namespace Salix.AssetPipeline;

internal sealed class CanvasParameterLayout
{
    internal int BlockSize { get; set; }
    internal List<(string Name, string Type, int Offset)> Parameters { get; } = [];
    internal List<string> Textures { get; } = [];
}

internal sealed unsafe class CanvasShaderReflection : SpirvStage
{
    private readonly HashSet<string> _names = new(StringComparer.Ordinal);

    private CanvasShaderReflection(SpirvModule module) : base(module, Backend.None) { }

    internal static CanvasParameterLayout Reflect(SpirvModule vertex, SpirvModule fragment)
    {
        new CanvasShaderReflection(vertex).ValidateInterface(vertex: true);
        CanvasShaderReflection shader = new(fragment);
        shader.ValidateInterface(vertex: false);
        CanvasParameterLayout layout = new();
        shader.ReadParameters(layout);
        shader.ReadTextures(layout);
        return layout;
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

        foreach (ResourceType type in BindingKinds)
        {
            if (!vertex && type is ResourceType.UniformBuffer or ResourceType.SeparateImage or ResourceType.SeparateSamplers)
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
                InterpolationFlags(variable.Id) != 0)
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
        foreach (CombinedImageSampler pair in CombineSamplers())
        {
            if (DecorationValue(pair.ImageId, Decoration.Binding) != DecorationValue(pair.SamplerId, Decoration.Binding))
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
}
