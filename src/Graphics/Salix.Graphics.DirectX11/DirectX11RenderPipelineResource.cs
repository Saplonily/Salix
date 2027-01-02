using Silk.NET.Core.Native;
using Silk.NET.Direct3D11;
using D3DPrimitiveTopology = Silk.NET.Core.Native.D3DPrimitiveTopology;

namespace Salix.Graphics.DirectX11;

internal sealed class DirectX11RenderPipelineResource : DirectX11Resource
{
    public required ResourceId Program;
    public required FramebufferFormat FramebufferFormat;
    public ComPtr<ID3D11InputLayout> InputLayout;
    public ComPtr<ID3D11RasterizerState> RasterizerState;
    public ComPtr<ID3D11DepthStencilState> DepthStencilState;
    public ComPtr<ID3D11BlendState> BlendState;
    public D3DPrimitiveTopology PrimitiveTopology;

    public override void Destroy()
    {
        InputLayout.Dispose();
        InputLayout = default;
        RasterizerState.Dispose();
        RasterizerState = default;
        DepthStencilState.Dispose();
        DepthStencilState = default;
        BlendState.Dispose();
        BlendState = default;
    }
}

