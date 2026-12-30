using System.Runtime.InteropServices;

namespace Salix.Tests.Graphics;

/// <summary>
/// Viewport scene. The full-window textured quad is drawn with a viewport that covers only a sub-rectangle, so the
/// frame shows the scene squeezed into a band at a known offset and the clear color everywhere else. It pins the
/// viewport origin convention, which is top-left in Salix but bottom-left in OpenGL.
/// </summary>
internal sealed class ViewportScene : VisualScene
{
    public const string SceneName = "viewport";

    private readonly RenderPipeline _pipeline;
    private readonly UniformSet _uniformSet;
    private readonly VertexArray _vertexArray;
    private readonly IndexArray _indexArray;

    private ViewportScene(RenderingDevice device)
    {
        Texture2D texture = Track(new Texture2D(device, 4, 4, DataFormat.R8G8B8A8Srgb, QuadrantScene.QuadrantPixels));
        Sampler sampler = Track(new Sampler(device, new SamplerState(MagnificationFilter: SamplerFilter.Nearest, MinificationFilter: SamplerFilter.Nearest)));

        byte[] vertices = QuadrantScene.VertexData(1.0f);
        VertexBuffer vertexBuffer = Track(new VertexBuffer(device, (uint)vertices.Length, vertices));

        uint[] indices = [0u, 1u, 2u, 0u, 2u, 3u];
        IndexBuffer indexBuffer = Track(new IndexBuffer(device, (uint)(indices.Length * sizeof(uint)), IndexBufferFormat.UInt32, MemoryMarshal.AsBytes(indices.AsSpan())));

        VertexFormat vertexFormat = new(
            new VertexAttribute(0, "POSITION", 0, DataFormat.R32G32Float, 0, 16),
            new VertexAttribute(1, "TEXCOORD", 0, DataFormat.R32G32Float, 8, 16));

        _vertexArray = Track(new VertexArray(device, 4, vertexFormat, [vertexBuffer]));
        _indexArray = Track(new IndexArray(device, indexBuffer, 0, (uint)indices.Length));

        ShaderProgram program = Program(device, QuadrantScene.TexturedQuadVertexShader, QuadrantScene.TexturedPixelShader);

        _uniformSet = Track(new UniformSet(
            device,
            [new BoundUniform(0, texture, sampler)],
            program,
            0));
        _pipeline = Pipeline(device, program, vertexFormat, RenderPrimitive.Triangles, NoCulling, NoDepth);
    }

    public override string Name => SceneName;

    public static ViewportScene Create(RenderingDevice device) => new(device);

    public override void AssertLayout(RenderedImage image)
    {
        // The first draw is squeezed into the viewport rectangle at (48, 32) with size 160x96.
        PixelAssert.Matches(image, 56, 40, 255, 255, 255, "marker texel inside the first viewport");
        PixelAssert.Matches(image, 180, 50, 40, 200, 60, "top-right quadrant inside the first viewport");
        PixelAssert.Matches(image, 60, 120, 50, 80, 220, "bottom-left quadrant inside the first viewport");
        PixelAssert.Matches(image, 190, 120, 230, 200, 60, "bottom-right quadrant inside the first viewport");

        // The second draw uses the viewport at (16, 160) with size 96x64, so the second rectangle must replace the
        // viewport state of the first one.
        PixelAssert.Matches(image, 50, 180, 220, 40, 40, "top-left quadrant inside the second viewport");
        PixelAssert.Matches(image, 75, 180, 40, 200, 60, "top-right quadrant inside the second viewport");
        PixelAssert.Matches(image, 50, 205, 50, 80, 220, "bottom-left quadrant inside the second viewport");
        PixelAssert.Matches(image, 75, 205, 230, 200, 60, "bottom-right quadrant inside the second viewport");

        // Everything outside both viewports keeps the clear color.
        PixelAssert.SameAs(image, 10, 10, 250, 250, "area outside the viewports");
        PixelAssert.SameAs(image, 250, 10, 250, 250, "area outside the viewports");
    }

    public override void Draw(RenderingDevice device, int width, int height)
    {
        long drawList = device.DrawListBeginForScreen(0, new ClearColor(0.05f, 0.06f, 0.12f, 1.0f));
        device.DrawListBindRenderPipeline(drawList, _pipeline);
        device.DrawListBindVertexArray(drawList, _vertexArray);
        device.DrawListBindIndexArray(drawList, _indexArray);
        device.DrawListBindUniformSet(drawList, _uniformSet, 0);

        // Two draws with different viewports, so the second one must replace the first one's viewport state.
        device.DrawListSetViewport(drawList, 48, 32, 160, 96);
        device.DrawListDrawIndexed(drawList, _indexArray.IndexCount);

        device.DrawListSetViewport(drawList, 16, 160, 96, 64);
        device.DrawListDrawIndexed(drawList, _indexArray.IndexCount);

        device.DrawListEnd();
    }
}



