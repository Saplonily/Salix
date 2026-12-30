using Silk.NET.Core.Native;
using Silk.NET.Direct3D11;
using D3DPrimitiveTopology = Silk.NET.Core.Native.D3DPrimitiveTopology;
using DxgiFormat = Silk.NET.DXGI.Format;

namespace Salix.Graphics.DirectX11;

internal sealed class DirectX11TextureResource : DirectX11Resource
{
    public ComPtr<ID3D11Resource> Resource;
    public ComPtr<ID3D11ShaderResourceView> ShaderResourceView;
    public TextureFormat Format;
    public int MipLevels = 1;
    public int ArrayLayers = 1;
    public int SampleCount = 1;

    public bool IsMultisampled => SampleCount > 1;

    public override void Destroy()
    {
        ShaderResourceView.Dispose();
        ShaderResourceView = default;
        Resource.Dispose();
        Resource = default;
    }
}

