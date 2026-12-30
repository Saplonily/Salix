using Silk.NET.Core.Native;
using Silk.NET.Direct3D11;
using D3DPrimitiveTopology = Silk.NET.Core.Native.D3DPrimitiveTopology;
using DxgiFormat = Silk.NET.DXGI.Format;

namespace Salix.Graphics.DirectX11;

internal sealed class DirectX11ShaderProgramResource : DirectX11Resource
{
    public ComPtr<ID3D11VertexShader> VertexShader;
    public ComPtr<ID3D11PixelShader> PixelShader;
    public byte[] VertexShaderBytecode = [];
    public byte[] VertexSpirv = [];
    public string VertexEntryPoint = "main";

    public override void Destroy()
    {
        VertexShader.Dispose();
        VertexShader = default;
        PixelShader.Dispose();
        PixelShader = default;
        VertexShaderBytecode = [];
        VertexSpirv = [];
    }
}

