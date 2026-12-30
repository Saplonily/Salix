namespace Salix.Tests;

/// <summary>Arguments of one <see cref="IRenderingDeviceBackend.RenderPipelineCreate"/> call.</summary>
internal sealed record RenderPipelineRequest(
    ResourceId ShaderProgram,
    FramebufferFormat FramebufferFormat,
    VertexFormat VertexFormat,
    RenderPrimitive Primitive,
    PipelineRasterizationState Rasterization,
    PipelineMultisampleState Multisample,
    PipelineDepthStencilState DepthStencil,
    PipelineColorBlendState ColorBlend
);

