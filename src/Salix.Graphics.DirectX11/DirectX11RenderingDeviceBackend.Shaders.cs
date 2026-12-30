using System.Runtime.InteropServices;
using System.Text;
using Silk.NET.Core.Native;
using Silk.NET.Direct3D.Compilers;
using Silk.NET.Direct3D11;
using Silk.NET.Maths;
using DxgiFormat = Silk.NET.DXGI.Format;
using DxgiSampleDesc = Silk.NET.DXGI.SampleDesc;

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

    public ResourceId ShaderCreateFromSpirv(ShaderStage stage, ReadOnlySpan<byte> spirv, string entryPoint)
    {
        // Vertex shaders are compiled lazily at pipeline creation, when the vertex format (and therefore the
        // semantic remap) is known. Fragment shaders have no vertex inputs, so they compile immediately.
        if (stage == ShaderStage.Vertex)
        {
            return _resources.Add(new DirectX11ShaderResource
            {
                Stage = stage,
                Spirv = spirv.ToArray(),
                EntryPoint = entryPoint
            });
        }

        byte[] bytecode = CompileSpirvToBytecode(stage, spirv, entryPoint, []);
        return CreateShader(stage, bytecode, spirv.ToArray(), entryPoint);
    }

    private byte[] CompileSpirvToBytecode(ShaderStage stage, ReadOnlySpan<byte> spirv, string entryPoint, ReadOnlySpan<VertexAttribute> vertexAttributes)
    {
        string source = SpirvTranspiler.TranspileToHlsl(spirv, stage, entryPoint, vertexAttributes);
        byte[] sourceBytes = Encoding.UTF8.GetBytes(source);
        string profile = stage == ShaderStage.Vertex ? "vs_5_0" : "ps_5_0";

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

            throw new SalixBackendException(stage == ShaderStage.Vertex
                ? SR.VertexShaderCompilationFailed(log)
                : SR.PixelShaderCompilationFailed(log));
        }

        byte[] bytecode = shaderBlob.Get().Buffer.ToArray();

        shaderBlob.Dispose();
        errorBlob.Dispose();

        return bytecode;
    }

    public ResourceId ShaderProgramCreate(ResourceId vertexShader, ResourceId fragmentShader)
    {
        DirectX11ShaderResource vertex = Get<DirectX11ShaderResource>(vertexShader);
        DirectX11ShaderResource fragment = Get<DirectX11ShaderResource>(fragmentShader);

        if (vertex.Stage != ShaderStage.Vertex)
        {
            throw new SalixBackendException(SR.ShaderStageMismatch(vertexShader, vertex.Stage, ShaderStage.Vertex));
        }

        if (fragment.Stage != ShaderStage.Fragment)
        {
            throw new SalixBackendException(SR.ShaderStageMismatch(fragmentShader, fragment.Stage, ShaderStage.Fragment));
        }

        ComPtr<ID3D11VertexShader> programVertexShader = default;
        ComPtr<ID3D11PixelShader> programPixelShader = default;

        byte[] vertexBytecode = vertex.Bytecode;
        if (vertexBytecode.Length == 0 && vertex.Spirv.Length > 0)
        {
            // Placeholder compile without a semantic remap; pipelines recompile with the real vertex format.
            vertexBytecode = CompileSpirvToBytecode(ShaderStage.Vertex, vertex.Spirv, vertex.EntryPoint, []);
        }

        fixed (byte* bytecodePointer = vertexBytecode)
        {
            SilkMarshal.ThrowHResult(_device->CreateVertexShader(
                bytecodePointer,
                (nuint)vertexBytecode.Length,
                null,
                programVertexShader.GetAddressOf()));
        }

        fixed (byte* fragmentBytecode = fragment.Bytecode)
        {
            SilkMarshal.ThrowHResult(_device->CreatePixelShader(
                fragmentBytecode,
                (nuint)fragment.Bytecode.Length,
                null,
                programPixelShader.GetAddressOf()));
        }

        // The program owns its own shader objects: callers may release the Shader resources right after linking,
        // and a bound pipeline must keep working after that.
        return _resources.Add(new DirectX11ShaderProgramResource
        {
            VertexShader = programVertexShader,
            PixelShader = programPixelShader,
            VertexShaderBytecode = vertexBytecode,
            VertexSpirv = vertex.Spirv,
            VertexEntryPoint = vertex.EntryPoint
        });
    }

    public ResourceId UniformSetCreate(ReadOnlySpan<BackendUniform> uniforms, ResourceId shaderProgram, uint setIndex)
    {
        Get<DirectX11ShaderProgramResource>(shaderProgram);

        return _resources.Add(new DirectX11UniformSetResource { Uniforms = uniforms.ToArray(), SetIndex = setIndex });
    }

    private ResourceId CreateShader(ShaderStage stage, byte[] bytecode, byte[] spirv, string entryPoint)
    {
        ComPtr<ID3D11VertexShader> vertexShader = default;
        ComPtr<ID3D11PixelShader> pixelShader = default;

        fixed (byte* pointer = bytecode)
        {
            if (stage == ShaderStage.Vertex)
            {
                SilkMarshal.ThrowHResult(_device->CreateVertexShader(
                    pointer,
                    (nuint)bytecode.Length,
                    null,
                    vertexShader.GetAddressOf()));
            }
            else
            {
                SilkMarshal.ThrowHResult(_device->CreatePixelShader(
                    pointer,
                    (nuint)bytecode.Length,
                    null,
                    pixelShader.GetAddressOf()));
            }
        }

        return _resources.Add(new DirectX11ShaderResource
        {
            Stage = stage,
            Bytecode = bytecode,
            Spirv = spirv,
            EntryPoint = entryPoint,
            VertexShader = vertexShader,
            PixelShader = pixelShader
        });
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
