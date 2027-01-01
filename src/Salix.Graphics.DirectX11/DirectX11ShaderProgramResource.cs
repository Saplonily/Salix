using Silk.NET.Core.Native;
using Silk.NET.Direct3D11;

namespace Salix.Graphics.DirectX11;

internal sealed class DirectX11ShaderProgramResource : DirectX11Resource
{
    public ComPtr<ID3D11VertexShader> VertexShader;
    public ComPtr<ID3D11PixelShader> PixelShader;
    public required byte[] VertexShaderBytecode;

    public override void Destroy()
    {
        VertexShader.Dispose();
        VertexShader = default;
        PixelShader.Dispose();
        PixelShader = default;
    }
}

