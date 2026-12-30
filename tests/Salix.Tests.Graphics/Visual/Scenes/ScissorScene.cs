using System.Runtime.InteropServices;

namespace Salix.Tests.Graphics;

/// <summary>
/// Scissor scene. The full-window textured quad is drawn with a scissor rectangle, so only a stripe inside that
/// rectangle is written and the rest keeps the clear color. It pins the scissor origin convention, which is top-left in
/// Salix but bottom-left in OpenGL.
/// </summary>
internal sealed class ScissorScene : VisualScene
{
    public const string SceneName = "scissor";

    private readonly RenderPipeline _pipeline;
    private readonly UniformSet _uniformSet;
    private readonly VertexArray _vertexArray;
    private readonly IndexArray _indexArray;

    private ScissorScene(RenderingDevice device)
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

    public static ScissorScene Create(RenderingDevice device) => new(device);

    public override void AssertLayout(RenderedImage image)
    {
        // The full-screen quad is clipped to the scissor rectangle at (64, 96) with size 128x64.
        PixelAssert.Matches(image, 70, 100, 220, 40, 40, "top-left quadrant inside the scissor rectangle");
        PixelAssert.Matches(image, 180, 105, 40, 200, 60, "top-right quadrant inside the scissor rectangle");
        PixelAssert.Matches(image, 70, 150, 50, 80, 220, "bottom-left quadrant inside the scissor rectangle");
        PixelAssert.Matches(image, 180, 150, 230, 200, 60, "bottom-right quadrant inside the scissor rectangle");

        // The second draw is clipped to the scissor rectangle at (200, 176) with size 48x64, which lies inside the
        // bottom-right quadrant of the scene.
        PixelAssert.Matches(image, 220, 200, 230, 200, 60, "area inside the second scissor rectangle");

        // Everything outside both scissor rectangles keeps the clear color.
        PixelAssert.SameAs(image, 10, 10, 250, 250, "area outside the scissor rectangles");
        PixelAssert.SameAs(image, 128, 60, 250, 250, "area above the first scissor rectangle");
    }

    public override void Draw(RenderingDevice device, int width, int height)
    {
        long drawList = device.DrawListBeginForScreen(0, new ClearColor(0.05f, 0.06f, 0.12f, 1.0f));
        device.DrawListSetViewport(drawList, 0, 0, width, height);
        device.DrawListBindRenderPipeline(drawList, _pipeline);
        device.DrawListBindVertexArray(drawList, _vertexArray);
        device.DrawListBindIndexArray(drawList, _indexArray);
        device.DrawListBindUniformSet(drawList, _uniformSet, 0);

        // Two draws with different scissor rectangles, so the second one must replace the first one's scissor state.
        device.DrawListSetScissor(drawList, 64, 96, 128, 64);
        device.DrawListDrawIndexed(drawList, _indexArray.IndexCount);

        device.DrawListSetScissor(drawList, 200, 176, 48, 64);
        device.DrawListDrawIndexed(drawList, _indexArray.IndexCount);

        device.DrawListEnd();
    }
}


