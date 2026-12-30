namespace Salix;

/// <summary>Rasterization state.</summary>
public readonly record struct PipelineRasterizationState(
    bool Wireframe = false,
    PolygonCullMode CullMode = PolygonCullMode.Back,
    PolygonFrontFace FrontFace = PolygonFrontFace.CounterClockwise,
    bool DepthClampEnabled = false
);

