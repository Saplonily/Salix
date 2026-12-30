using Silk.NET.Core.Native;
using Silk.NET.Direct3D11;
using D3DPrimitiveTopology = Silk.NET.Core.Native.D3DPrimitiveTopology;
using DxgiFormat = Silk.NET.DXGI.Format;

namespace Salix.Graphics.DirectX11;

internal sealed class DirectX11FramebufferResource : DirectX11Resource
{
    public ComPtr<ID3D11RenderTargetView>[] RenderTargetViews = [];
    public ComPtr<ID3D11DepthStencilView> DepthStencilView;

    /// <summary>Texture resources of the color attachments in attachment order; the depth attachment is not included.</summary>
    public ResourceId[] ColorTextures = [];

    public required FramebufferFormat Format;
    public int Width;
    public int Height;

    /// <summary>Whether the depth attachment has stencil bits and therefore takes part in stencil clears.</summary>
    public bool HasStencil;

    public override void Destroy()
    {
        foreach (ComPtr<ID3D11RenderTargetView> renderTargetView in RenderTargetViews)
        {
            renderTargetView.Dispose();
        }

        RenderTargetViews = [];
        DepthStencilView.Dispose();
        DepthStencilView = default;
    }
}

