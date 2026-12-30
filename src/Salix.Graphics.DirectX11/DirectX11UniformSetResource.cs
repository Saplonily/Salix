using Silk.NET.Core.Native;
using Silk.NET.Direct3D11;
using D3DPrimitiveTopology = Silk.NET.Core.Native.D3DPrimitiveTopology;
using DxgiFormat = Silk.NET.DXGI.Format;

namespace Salix.Graphics.DirectX11;

internal sealed class DirectX11UniformSetResource : DirectX11Resource
{
    public BackendUniform[] Uniforms = [];
    public uint SetIndex;

    public override void Destroy()
    {
    }
}

