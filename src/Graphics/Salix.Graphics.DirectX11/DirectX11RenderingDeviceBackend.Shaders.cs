using System.Runtime.InteropServices;
using Silk.NET.Core.Native;
using Silk.NET.Direct3D11;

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

    public ResourceId ShaderProgramCreate(in ShaderProgramCode code)
    {
        byte[] vertexBytecode = CompileHlsl(code.Vertex, vertex: true);
        byte[] pixelBytecode = CompileHlsl(code.Fragment, vertex: false);
        DirectX11ShaderProgramResource program = new() { VertexShaderBytecode = vertexBytecode };
        try
        {
            ComPtr<ID3D11VertexShader> vertexShader = default;
            fixed (byte* pointer = vertexBytecode)
            {
                SilkMarshal.ThrowHResult(_device->CreateVertexShader(pointer, (nuint)vertexBytecode.Length, null, vertexShader.GetAddressOf()));
            }
            program.VertexShader = vertexShader;

            ComPtr<ID3D11PixelShader> pixelShader = default;
            fixed (byte* pointer = pixelBytecode)
            {
                SilkMarshal.ThrowHResult(_device->CreatePixelShader(pointer, (nuint)pixelBytecode.Length, null, pixelShader.GetAddressOf()));
            }
            program.PixelShader = pixelShader;
            return _resources.Add(program);
        }
        catch
        {
            program.Destroy();
            throw;
        }
    }

    private static byte[] CompileHlsl(ReadOnlySpan<byte> source, bool vertex)
    {
        ComPtr<ID3D10Blob> shaderBlob = default;
        ComPtr<ID3D10Blob> errorBlob = default;
        try
        {
            int result;
            fixed (byte* pointer = source)
            {
                result = Compiler.Compile(pointer, (nuint)source.Length, "SalixShader", null, null, "main",
                    vertex ? "vs_5_0" : "ps_5_0", 0, 0, shaderBlob.GetAddressOf(), errorBlob.GetAddressOf());
            }
            if (result < 0)
            {
                string log = errorBlob.Handle is null
                    ? DirectX11Result.Describe(result)
                    : Marshal.PtrToStringAnsi((nint)errorBlob.Get().GetBufferPointer()) ?? string.Empty;
                throw new SalixBackendException(vertex ? SR.VertexShaderCompilationFailed(log) : SR.PixelShaderCompilationFailed(log));
            }
            return shaderBlob.Get().Buffer.ToArray();
        }
        finally
        {
            shaderBlob.Dispose();
            errorBlob.Dispose();
        }
    }

    public ResourceId UniformSetCreate(ReadOnlySpan<BackendUniform> uniforms, ResourceId shaderProgram, uint setIndex)
    {
        Get<DirectX11ShaderProgramResource>(shaderProgram);

        return _resources.Add(new DirectX11UniformSetResource { Uniforms = uniforms.ToArray(), SetIndex = setIndex });
    }

    private ComPtr<ID3D11InputLayout> CreateInputLayout(ReadOnlySpan<VertexAttribute> attributes, byte[] bytecode)
    {
        ComPtr<ID3D11InputLayout> inputLayout = default;
        // SPIRV-Cross emits TEXCOORDn for user vertex inputs at location n.
        fixed (byte* semantic = "TEXCOORD"u8)
        fixed (InputElementDesc* descriptors = new InputElementDesc[attributes.Length])
        fixed (byte* shaderBytecode = bytecode)
        {
            for (int index = 0; index < attributes.Length; index++)
            {
                VertexAttribute attribute = attributes[index];
                bool isInstance = attribute.Frequency == VertexFrequency.Instance;
                descriptors[index] = new InputElementDesc
                {
                    SemanticName = semantic,
                    SemanticIndex = attribute.Location,
                    Format = DirectX11Conversions.ToDxgiFormat(attribute.Format),
                    InputSlot = isInstance ? 1u : 0u,
                    AlignedByteOffset = attribute.OffsetInBytes,
                    InputSlotClass = isInstance ? InputClassification.PerInstanceData : InputClassification.PerVertexData,
                    InstanceDataStepRate = isInstance ? 1u : 0u
                };
            }

            SilkMarshal.ThrowHResult(_device->CreateInputLayout(
                descriptors,
                (uint)attributes.Length,
                shaderBytecode,
                (nuint)bytecode.Length,
                inputLayout.GetAddressOf()));
        }

        return inputLayout;
    }
}
