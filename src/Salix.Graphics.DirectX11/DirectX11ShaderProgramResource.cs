using Silk.NET.Core.Native;
using Silk.NET.Direct3D11;

namespace Salix.Graphics.DirectX11;

internal sealed class DirectX11ShaderProgramResource : DirectX11Resource
{
    public ComPtr<ID3D11PixelShader> PixelShader;
    public required byte[] VertexShaderBytecode;
    public required byte[] VertexSpirv;
    public required string VertexEntryPoint;

    public override void Destroy()
    {
        PixelShader.Dispose();
        PixelShader = default;
    }
}

