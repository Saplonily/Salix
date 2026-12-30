namespace Salix.Tests.Graphics;

/// <summary>
/// Visual tests. Every scene is drawn by each supported graphics backend on a hidden window and compared against one shared
/// reference image per scene; backend differences are expected, so the comparison allows a per-channel delta and a
/// share of differing pixels. Scenes that would bake an API convention into an image are checked by property instead
/// (culling, index format, dynamic buffer updates).
/// </summary>
[TestClass]
[GraphicsEnvironment]
public sealed class RenderedOutputTests
{
    private const int SceneWidth = 256;
    private const int SceneHeight = 256;
    private const int ResizedWidth = 320;
    private const int ResizedHeight = 180;

    /// <summary>Per-channel difference allowed before a pixel counts as different; covers 8-bit rounding per backend.</summary>
    private const int ChannelTolerance = 2;

    /// <summary>Share of pixels that may exceed <see cref="ChannelTolerance"/>; only edges and blend rounding land here.</summary>
    private const double AllowedDifferenceRatio = 0.005;

    [TestMethod]
    [DynamicData(nameof(BackendCases.Scenes), typeof(BackendCases))]
    public void Scene_MatchesReferenceImage(string backendName, string sceneName)
    {
        using BackendSession session = BackendSession.Start(backendName, SceneWidth, SceneHeight);
        using VisualScene scene = VisualScenes.Create(sceneName, session.Device);

        RenderedImage first = session.RenderAndCapture(scene);
        RenderedImage second = session.RenderAndCapture(scene);

        Assert.AreEqual(
            0,
            ImageComparison.Compare(first, second, channelTolerance: 0).DifferingPixels,
            $"{backendName}/{sceneName} produced a different frame on the second draw.");

        scene.AssertLayout(second);
        ReferenceImage.AssertMatches(backendName, sceneName, second, ChannelTolerance, AllowedDifferenceRatio);
    }

    [TestMethod]
    [DynamicData(nameof(BackendCases.All), typeof(BackendCases))]
    public void Quadrant_AfterResizeMatchesReferenceImage(string backendName)
    {
        using BackendSession session = BackendSession.Start(backendName, SceneWidth, SceneHeight);
        using QuadrantScene scene = QuadrantScene.Create(session.Device);

        // Finish the original frame so GLX can acquire a new back buffer at the resized dimensions.
        session.RenderAndPresent(scene);
        session.Resize(ResizedWidth, ResizedHeight);

        RenderedImage image = session.RenderAndCapture(scene);

        Assert.AreEqual(ResizedWidth, image.Width);
        Assert.AreEqual(ResizedHeight, image.Height);
        ReferenceImage.AssertMatches(backendName, "quadrant-resized", image, ChannelTolerance, AllowedDifferenceRatio);
    }

    [TestMethod]
    [DynamicData(nameof(BackendCases.All), typeof(BackendCases))]
    public void Quadrant_IndexFormatAndPrimitiveDoNotChangeTheImage(string backendName)
    {
        using BackendSession session = BackendSession.Start(backendName, SceneWidth, SceneHeight);
        using QuadrantScene triangles = QuadrantScene.Create(session.Device);
        using QuadrantScene strip = QuadrantScene.Create(session.Device, IndexBufferFormat.UInt16, RenderPrimitive.TriangleStrip);

        RenderedImage indexed = session.RenderAndCapture(triangles);
        RenderedImage stripped = session.RenderAndCapture(strip);

        ImageDifference difference = ImageComparison.Compare(indexed, stripped, channelTolerance: 0);
        Assert.AreEqual(
            0,
            difference.DifferingPixels,
            $"{backendName} renders a UInt16 triangle strip differently from UInt32 index triangles ({difference.DifferingPixels} pixels differ).");
    }

    [TestMethod]
    [DynamicData(nameof(BackendCases.All), typeof(BackendCases))]
    public void Culling_KeepsExactlyOneWinding(string backendName)
    {
        using BackendSession session = BackendSession.Start(backendName, SceneWidth, SceneHeight);
        using CullingScene scene = CullingScene.Create(session.Device);

        bool[] none = CoveredPixels(session.RenderAndCapture((device, width, height) => scene.Draw(device, width, height, PolygonCullMode.Disabled)));
        bool[] back = CoveredPixels(session.RenderAndCapture((device, width, height) => scene.Draw(device, width, height, PolygonCullMode.Back)));
        bool[] front = CoveredPixels(session.RenderAndCapture((device, width, height) => scene.Draw(device, width, height, PolygonCullMode.Front)));

        int noneCount = none.Count(static covered => covered);
        int backCount = back.Count(static covered => covered);
        int frontCount = front.Count(static covered => covered);

        Assert.IsGreaterThan(0, backCount, $"{backendName} culled both windings with back-face culling.");
        Assert.IsGreaterThan(0, frontCount, $"{backendName} culled both windings with front-face culling.");
        Assert.AreEqual(noneCount, backCount + frontCount, $"{backendName} culling must keep exactly one of the two triangles.");

        for (int index = 0; index < none.Length; index++)
        {
            Assert.IsFalse(back[index] && front[index], $"{backendName} kept the same triangle for back-face and front-face culling.");
        }
    }

    [TestMethod]
    [DynamicData(nameof(BackendCases.All), typeof(BackendCases))]
    public void TextureUpdate_ReplacesTheSampledPixels(string backendName)
    {
        using BackendSession session = BackendSession.Start(backendName, SceneWidth, SceneHeight);
        using QuadrantScene scene = QuadrantScene.CreateWithEmptyTexture(session.Device);

        RenderedImage empty = session.RenderAndCapture(scene);
        PixelAssert.Matches(empty, 32, 32, 0, 0, 0, "texture before the update");

        scene.Texture.UpdateData(QuadrantScene.QuadrantPixels);
        RenderedImage updated = session.RenderAndCapture(scene);

        PixelAssert.Matches(updated, 32, 32, 255, 255, 255, "marker texel after the update");
        PixelAssert.Matches(updated, 200, 32, 40, 200, 60, "top-right quadrant after the update");
    }

    [TestMethod]
    [DynamicData(nameof(BackendCases.All), typeof(BackendCases))]
    public void BufferUpdate_ReplacesTheRenderedGeometry(string backendName)
    {
        using BackendSession session = BackendSession.Start(backendName, SceneWidth, SceneHeight);
        using QuadrantScene scene = QuadrantScene.Create(session.Device);

        RenderedImage full = session.RenderAndCapture(scene);

        scene.VertexBuffer.UpdateData(0, QuadrantScene.VertexData(0.5f));
        RenderedImage shrunk = session.RenderAndCapture(scene);

        Assert.AreNotEqual(full.GetPixel(4, 4), shrunk.GetPixel(4, 4), "The shrunk quad must leave the window corner at the clear color.");
        PixelAssert.Matches(shrunk, 70, 70, 255, 255, 255, "marker texel inside the shrunk quad");

        scene.VertexBuffer.UpdateData(0, QuadrantScene.VertexData(1.0f));
        RenderedImage restored = session.RenderAndCapture(scene);

        Assert.AreEqual(
            0,
            ImageComparison.Compare(full, restored, channelTolerance: 0).DifferingPixels,
            $"{backendName} did not restore the original frame after writing the vertex buffer back.");
    }

    /// <summary>Marks every pixel that differs from the clear color sampled at the image corner.</summary>
    private static bool[] CoveredPixels(RenderedImage image)
    {
        var (clearRed, clearGreen, clearBlue, _) = image.GetPixel(0, 0);
        bool[] covered = new bool[image.Width * image.Height];

        for (int y = 0; y < image.Height; y++)
        {
            for (int x = 0; x < image.Width; x++)
            {
                var (red, green, blue, _) = image.GetPixel(x, y);
                covered[(y * image.Width) + x] =
                    Math.Abs(red - clearRed) > 8 ||
                    Math.Abs(green - clearGreen) > 8 ||
                    Math.Abs(blue - clearBlue) > 8;
            }
        }

        return covered;
    }
}


