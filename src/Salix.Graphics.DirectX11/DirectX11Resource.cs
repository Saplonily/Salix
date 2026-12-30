using Silk.NET.Core.Native;
using Silk.NET.Direct3D11;
using D3DPrimitiveTopology = Silk.NET.Core.Native.D3DPrimitiveTopology;
using DxgiFormat = Silk.NET.DXGI.Format;

namespace Salix.Graphics.DirectX11;

/// <summary>
/// Base class for Direct3D 11 objects managed by <see cref="ResourceTable{T}"/>. A resource keeps the interface reference
/// it created in a <see cref="ComPtr{T}"/> and releases it in <see cref="Destroy"/>.
/// </summary>
internal abstract class DirectX11Resource
{
    public abstract void Destroy();
}
