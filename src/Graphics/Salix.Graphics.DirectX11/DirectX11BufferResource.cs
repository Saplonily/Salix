using Silk.NET.Core.Native;
using Silk.NET.Direct3D11;
using D3DPrimitiveTopology = Silk.NET.Core.Native.D3DPrimitiveTopology;
using DxgiFormat = Silk.NET.DXGI.Format;

namespace Salix.Graphics.DirectX11;

internal sealed class DirectX11BufferResource : DirectX11Resource
{
    public ComPtr<ID3D11Buffer> Buffer;
    public uint SizeInBytes;
    public IndexBufferFormat IndexFormat;
    public byte[]? ConstantBufferContents;

    public override void Destroy()
    {
        Buffer.Dispose();
        Buffer = default;
    }
}

