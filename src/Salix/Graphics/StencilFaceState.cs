namespace Salix;

/// <summary>Stencil comparison and updates for one face orientation.</summary>
public readonly record struct StencilFaceState(
    CompareOperator CompareOperator,
    StencilOperation FailOperation = StencilOperation.Keep,
    StencilOperation DepthFailOperation = StencilOperation.Keep,
    StencilOperation PassOperation = StencilOperation.Keep
);

