using Silk.NET.Core.Native;
using Silk.NET.Direct3D11;
using D3DPrimitiveTopology = Silk.NET.Core.Native.D3DPrimitiveTopology;
using DxgiFormat = Silk.NET.DXGI.Format;

namespace Salix.Graphics.DirectX11;

internal sealed class DirectX11ShaderResource : DirectX11Resource
{
    public ComPtr<ID3D11VertexShader> VertexShader;
    public ComPtr<ID3D11PixelShader> PixelShader;
    public byte[] Bytecode = [];
    public byte[] Spirv = [];
    public string EntryPoint = "main";
    public ShaderStage Stage;

    public override void Destroy()
    {
        VertexShader.Dispose();
        VertexShader = default;
        PixelShader.Dispose();
        PixelShader = default;
    }
}

