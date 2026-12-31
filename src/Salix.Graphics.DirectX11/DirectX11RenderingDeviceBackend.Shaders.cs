using System.Runtime.InteropServices;
using System.Text;
using Silk.NET.Core.Native;
using Silk.NET.Direct3D11;
using ExecutionModel = Silk.NET.SPIRV.ExecutionModel;

namespace Salix.Graphics.DirectX11;

internal sealed unsafe partial class DirectX11RenderingDeviceBackend : IRenderingDeviceBackend, IDisposable
{
    public ResourceId SamplerCreate(in SamplerState state)
    {
        // The border color keeps its descriptor default of transparent black.
        SamplerDesc description = new()
        {
            Filter = DirectX11Conversions.ToFilter(state),
            AddressU = DirectX11Conversions.ToAddressMode(state.RepeatU),
            AddressV = DirectX11Conversions.ToAddressMode(state.RepeatV),
            AddressW = DirectX11Conversions.ToAddressMode(state.RepeatW),
            MipLODBias = 0.0f,
            MaxAnisotropy = (uint)MathF.Round(Math.Max(1.0f, state.AnisotropyMaximum)),
            ComparisonFunc = ComparisonFunc.Never,
            MinLOD = 0.0f,
            MaxLOD = float.MaxValue
        };

        ComPtr<ID3D11SamplerState> sampler = default;
        SilkMarshal.ThrowHResult(_device->CreateSamplerState(&description, sampler.GetAddressOf()));

        return _resources.Add(new DirectX11SamplerResource { Sampler = sampler });
    }

    public ResourceId ShaderProgramCreate(in ShaderCode vertex, in ShaderCode fragment)
    {
        // Validate both stages now. Pipelines with vertex attributes need a semantic remap later.
        byte[] vertexBytecode = CompileSpirvToBytecode(ExecutionModel.Vertex, vertex.Code, vertex.EntryPoint, []);
        byte[] pixelBytecode = CompileSpirvToBytecode(ExecutionModel.Fragment, fragment.Code, fragment.EntryPoint, []);
        DirectX11ShaderProgramResource program = new()
        {
            VertexShaderBytecode = vertexBytecode,
            VertexSpirv = vertex.Code.ToArray(),
            VertexEntryPoint = vertex.EntryPoint
        };
        ComPtr<ID3D11PixelShader> pixelShader = default;
        fixed (byte* pointer = pixelBytecode)
        {
            SilkMarshal.ThrowHResult(_device->CreatePixelShader(pointer, (nuint)pixelBytecode.Length, null, pixelShader.GetAddressOf()));
        }
        program.PixelShader = pixelShader;
        return _resources.Add(program);
    }

    private byte[] CompileSpirvToBytecode(ExecutionModel stage, ReadOnlySpan<byte> spirv, string entryPoint, ReadOnlySpan<VertexAttribute> vertexAttributes)
    {
        string source = SpirvTranspiler.TranspileToHlsl(spirv, stage, entryPoint, vertexAttributes);
        byte[] sourceBytes = Encoding.UTF8.GetBytes(source);
        string profile = stage == ExecutionModel.Vertex ? "vs_5_0" : "ps_5_0";

        ComPtr<ID3D10Blob> shaderBlob = default;
        ComPtr<ID3D10Blob> errorBlob = default;
        int result;

        fixed (byte* sourcePointer = sourceBytes)
        {
            result = Compiler.Compile(
                sourcePointer,
                (nuint)sourceBytes.Length,
                "SalixShader",
                null,
                null,
                // SPIRV-Cross wraps the selected SPIR-V entry point in an HLSL main function.
                "main",
                profile,
                0,
                0,
                shaderBlob.GetAddressOf(),
                errorBlob.GetAddressOf());
        }

        if (result < 0)
        {
            string log = errorBlob.Handle is null
                ? DirectX11Result.Describe(result)
                : Marshal.PtrToStringAnsi((nint)errorBlob.Get().GetBufferPointer()) ?? string.Empty;

            shaderBlob.Dispose();
            errorBlob.Dispose();

            throw new SalixBackendException(stage == ExecutionModel.Vertex
                ? SR.VertexShaderCompilationFailed(log)
                : SR.PixelShaderCompilationFailed(log));
        }

        byte[] bytecode = shaderBlob.Get().Buffer.ToArray();

        shaderBlob.Dispose();
        errorBlob.Dispose();

        return bytecode;
    }

    public ResourceId UniformSetCreate(ReadOnlySpan<BackendUniform> uniforms, ResourceId shaderProgram, uint setIndex)
    {
        Get<DirectX11ShaderProgramResource>(shaderProgram);

        return _resources.Add(new DirectX11UniformSetResource { Uniforms = uniforms.ToArray(), SetIndex = setIndex });
    }

    private ComPtr<ID3D11InputLayout> CreateInputLayout(ReadOnlySpan<VertexAttribute> attributes, byte[] bytecode)
    {
        InputElementDesc[] elements = new InputElementDesc[attributes.Length];
        uint[] nameOffsets = new uint[attributes.Length];
        byte[] semanticNames = BuildSemanticNameTable(attributes, nameOffsets);

        for (int index = 0; index < attributes.Length; index++)
        {
            VertexAttribute attribute = attributes[index];
            bool isInstance = attribute.Frequency == VertexFrequency.Instance;

            elements[index] = new InputElementDesc
            {
                SemanticIndex = attribute.SemanticIndex,
                Format = DirectX11Conversions.ToDxgiFormat(attribute.Format),
                InputSlot = isInstance ? 1u : 0u,
                AlignedByteOffset = attribute.OffsetInBytes,
                InputSlotClass = isInstance ? InputClassification.PerInstanceData : InputClassification.PerVertexData,
                InstanceDataStepRate = isInstance ? 1u : 0u
            };
        }

        ComPtr<ID3D11InputLayout> inputLayout = default;

        fixed (byte* names = semanticNames)
        fixed (InputElementDesc* descriptors = elements)
        fixed (byte* shaderBytecode = bytecode)
        {
            // The semantic names live in the pinned table, so the descriptors have to be pointed at it after pinning.
            for (int index = 0; index < elements.Length; index++)
            {
                descriptors[index].SemanticName = names + nameOffsets[index];
            }

            SilkMarshal.ThrowHResult(_device->CreateInputLayout(
                descriptors,
                (uint)elements.Length,
                shaderBytecode,
                (nuint)bytecode.Length,
                inputLayout.GetAddressOf()));
        }

        return inputLayout;
    }

    private static byte[] BuildSemanticNameTable(ReadOnlySpan<VertexAttribute> attributes, Span<uint> nameOffsets)
    {
        List<byte> table = [];

        for (int index = 0; index < attributes.Length; index++)
        {
            nameOffsets[index] = (uint)table.Count;
            table.AddRange(Encoding.UTF8.GetBytes(attributes[index].SemanticName));
            table.Add(0);
        }

        return [.. table];
    }

}
