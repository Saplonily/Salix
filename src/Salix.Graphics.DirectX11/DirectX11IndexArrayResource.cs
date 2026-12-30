using Silk.NET.Core.Native;
using Silk.NET.Direct3D11;
using D3DPrimitiveTopology = Silk.NET.Core.Native.D3DPrimitiveTopology;
using DxgiFormat = Silk.NET.DXGI.Format;

namespace Salix.Graphics.DirectX11;

internal sealed unsafe class DirectX11IndexArrayResource : DirectX11Resource
{
    public ID3D11Buffer* Buffer;
    public DxgiFormat Format;
    public uint OffsetInBytes;
    public uint Count;

    public override void Destroy()
    {
        // The index buffer is owned by its IndexBuffer resource; this resource only records the binding.
        Buffer = null;
    }
}

