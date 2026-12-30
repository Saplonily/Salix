namespace Salix.Tests.Graphics;

/// <summary>
/// One visual test scene: builds the GPU resources it needs, owns them, and draws a deterministic frame for a given
/// back buffer size. Scenes are backend agnostic and supply HLSL source for every shader.
/// </summary>
internal abstract class VisualScene : IDisposable
{
    private readonly Stack<IDisposable> _resources = [];

    public abstract string Name { get; }

    public abstract void Draw(RenderingDevice device, int width, int height);

    /// <summary>
    /// Checks the semantic layout of a captured frame with a handful of probes. Reference images catch regressions, this
    /// keeps the intended picture documented and still fails when a reference was regenerated from broken output.
    /// </summary>
    public virtual void AssertLayout(RenderedImage image)
    {
    }

    public void Dispose()
    {
        while (_resources.TryPop(out IDisposable? resource))
        {
            resource.Dispose();
        }
    }

    protected T Track<T>(T resource)
        where T : IDisposable
    {
        _resources.Push(resource);
        return resource;
    }

    protected ShaderProgram Program(RenderingDevice device, ShaderSource vertex, ShaderSource pixel)
    {
        using Shader vertexShader = new(device, ShaderStage.Vertex, SpirvCompiler.Compile(vertex.Hlsl, ShaderStage.Vertex));
        using Shader pixelShader = new(device, ShaderStage.Fragment, SpirvCompiler.Compile(pixel.Hlsl, ShaderStage.Fragment));
        return Track(new ShaderProgram(device, vertexShader, pixelShader));
    }

    protected RenderPipeline Pipeline(
        RenderingDevice device,
        ShaderProgram program,
        VertexFormat vertexFormat,
        RenderPrimitive primitive,
        PipelineRasterizationState rasterization,
        PipelineDepthStencilState depthStencil,
        PipelineColorBlendState? colorBlend = null)
        => Track(new RenderPipeline(
            device,
            program,
            device.ScreenFormat,
            vertexFormat,
            primitive,
            rasterization,
            new PipelineMultisampleState(),
            depthStencil,
            colorBlend ?? new PipelineColorBlendState()));

    protected static bool IsClear(RenderedImage image, int x, int y, int clearRed, int clearGreen, int clearBlue)
    {
        var (red, green, blue, _) = image.GetPixel(x, y);

        return Math.Abs(red - clearRed) <= 8 && Math.Abs(green - clearGreen) <= 8 && Math.Abs(blue - clearBlue) <= 8;
    }

    protected static PipelineRasterizationState NoCulling => new(CullMode: PolygonCullMode.Disabled);

    protected static PipelineDepthStencilState NoDepth => new(EnableDepthTest: false, EnableDepthWrite: false);

    protected static PipelineColorBlendState Blending(PipelineColorBlendAttachment attachment) => new() { Attachments = [attachment] };
}
