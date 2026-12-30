using Silk.NET.Core.Native;
using Silk.NET.Direct3D11;
using D3DPrimitiveTopology = Silk.NET.Core.Native.D3DPrimitiveTopology;
using DxgiFormat = Silk.NET.DXGI.Format;

namespace Salix.Graphics.DirectX11;

internal sealed unsafe class DirectX11RenderPipelineResource : DirectX11Resource
{
    public ResourceId Program;
    public required FramebufferFormat FramebufferFormat;
    public ComPtr<ID3D11InputLayout> InputLayout;

    // The pixel shader belongs to the shader program, which outlives every pipeline created from it.
    // The vertex shader is owned here because its bytecode depends on the pipeline's vertex format.
    public ComPtr<ID3D11VertexShader> VertexShaderObject;
    public ID3D11VertexShader* VertexShader;
    public ID3D11PixelShader* PixelShader;

    public ComPtr<ID3D11RasterizerState> RasterizerState;
    public ComPtr<ID3D11DepthStencilState> DepthStencilState;
    public ComPtr<ID3D11BlendState> BlendState;
    public D3DPrimitiveTopology PrimitiveTopology;

    public override void Destroy()
    {
        InputLayout.Dispose();
        InputLayout = default;
        VertexShaderObject.Dispose();
        VertexShaderObject = default;
        RasterizerState.Dispose();
        RasterizerState = default;
        DepthStencilState.Dispose();
        DepthStencilState = default;
        BlendState.Dispose();
        BlendState = default;
    }
}

