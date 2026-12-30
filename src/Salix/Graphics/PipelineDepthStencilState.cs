namespace Salix;

/// <summary>Depth and stencil test state. Stencil testing requires a stencil attachment.</summary>
public readonly record struct PipelineDepthStencilState(
    bool EnableDepthTest = true,
    bool EnableDepthWrite = true,
    CompareOperator DepthCompareOperator = CompareOperator.Less,
    bool EnableStencilTest = false,
    StencilFaceState FrontStencil = default,
    StencilFaceState BackStencil = default,
    byte StencilReadMask = byte.MaxValue,
    byte StencilWriteMask = byte.MaxValue
);

