using Silk.NET.Core.Native;
using Silk.NET.Direct3D11;
using D3DPrimitiveTopology = Silk.NET.Core.Native.D3DPrimitiveTopology;
using DxgiFormat = Silk.NET.DXGI.Format;

namespace Salix.Graphics.DirectX11;

internal sealed unsafe class DirectX11VertexArrayResource : DirectX11Resource
{
    public ID3D11Buffer*[] Buffers = [];
    public uint[] Strides = [];
    public uint[] Offsets = [];
    public uint VertexCount;

    public override void Destroy()
    {
        // Vertex buffers are owned by their buffer resources; this resource only records the binding layout.
        Buffers = [];
        Strides = [];
        Offsets = [];
    }
}

