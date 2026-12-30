namespace Salix;

public sealed class RenderPipeline : GraphicsResource
{
    public RenderPipeline(
        RenderingDevice device,
        ShaderProgram shaderProgram,
        FramebufferFormat framebufferFormat,
        VertexFormat vertexFormat,
        RenderPrimitive primitive,
        in PipelineRasterizationState rasterizationState,
        in PipelineMultisampleState multisampleState,
        in PipelineDepthStencilState depthStencilState,
        PipelineColorBlendState colorBlendState)
        : base(device)
    {
        ArgumentNullException.ThrowIfNull(framebufferFormat);
        ArgumentNullException.ThrowIfNull(vertexFormat);
        ArgumentNullException.ThrowIfNull(colorBlendState);
        Handle = device.Backend.RenderPipelineCreate(device.HandleOf(shaderProgram), framebufferFormat, vertexFormat,
            primitive, rasterizationState, multisampleState, depthStencilState, colorBlendState);
        Primitive = primitive;
    }

    public RenderPrimitive Primitive { get; }
}

