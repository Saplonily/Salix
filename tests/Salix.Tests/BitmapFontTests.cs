using System.Drawing;
using System.Numerics;
using System.Runtime.InteropServices;
using Salix.Rendering;
using Salix.Resource;

namespace Salix.Tests;

[TestClass]
public sealed class BitmapFontTests
{
    private const string Metrics = """
        # salix-font v2
        metrics 7 10
        U+0020 3 0 0
        U+0041 5 0 -7 0 0 1 1
        U+20000 9 0 -7 1 0 1 1
        """;

    private const string Kerned = """
        # salix-font v3
        metrics 7 10
        U+0020 3 0 0
        U+003F 2 0 -7 0 0 1 1
        U+0041 5 -1 -8 0 0 1 1
        U+20000 9 0 -7 1 0 1 1
        kern U+0041 U+20000 -1.5
        kern U+0041 U+003F 0.5
        """;

    [TestMethod]
    [DataRow("\n")]
    [DataRow("\r")]
    [DataRow("\r\n")]
    public void Measure_UsesLongestLineAndCountsUnicodeScalars(string newline)
    {
        FakeRenderingDeviceBackend backend = new();
        using BitmapFont font = Load(backend, Metrics + "\nU+003F 2 0 -7");

        Assert.AreEqual(Vector2.Zero, font.Measure(""));
        Assert.AreEqual(new Vector2(3, 10), font.Measure(" "));
        Assert.AreEqual(new Vector2(9, 10), font.Measure("\U00020000"));
        Assert.AreEqual(new Vector2(2, 10), font.Measure("\U0001F642"));
        Assert.AreEqual(new Vector2(24, 40), font.Measure($"AA{newline} \U00020000", scale: 2));
    }

    [TestMethod]
    public void Layout_SeparatesAdvancesFromInkAndPreservesUtf16RangesAndEmptyLines()
    {
        using BitmapFont font = Load(new(), Kerned);
        const string text = "A\U00020000 \r\n\nA\U0001F642\r";
        TextLayout layout = font.CreateLayout(text, 2);
        Assert.AreEqual(new Vector2(31, 80), layout.Size);
        Assert.AreEqual(font.Measure(text, 2), layout.Size);
        Assert.AreEqual(new Vector2(0, 60), layout.EndOffset);
        Assert.AreEqual(new RectangleF(-2, -2, 15, 44), layout.InkBounds);
        Assert.AreEqual(4, layout.Lines.Length);
        Assert.AreEqual(4, layout.Glyphs.Length);
        Assert.AreEqual((0, 4, 0, 2, 31f, 14f), Line(layout.Lines[0]));
        Assert.AreEqual((6, 0, 2, 0, 0f, 34f), Line(layout.Lines[1]));
        Assert.AreEqual((7, 3, 2, 2, 15f, 54f), Line(layout.Lines[2]));
        Assert.AreEqual((11, 0, 4, 0, 0f, 74f), Line(layout.Lines[3]));
        Assert.AreEqual(new Vector2(7, 0), layout.Glyphs[1].Position);
        TextGlyph replacement = layout.Glyphs[3];
        Assert.AreEqual((8, 2, new Vector2(11, 40)), (replacement.TextStart, replacement.TextLength, replacement.Position));
        Assert.IsTrue(font.CreateLayout("").Lines.IsEmpty);
        Assert.AreEqual(RectangleF.Empty, font.CreateLayout(" ").InkBounds);

        static (int, int, int, int, float, float) Line(TextLine line) =>
            (line.TextStart, line.TextLength, line.GlyphStart, line.GlyphCount, line.Width, line.Baseline);
    }

    [TestMethod]
    public void Pen_PreservesKerningAndCrLfAcrossWritesAndResetsOnExplicitNewLine()
    {
        FakeRenderingDeviceBackend backend = new();
        RenderingDevice device = new(backend);
        using BitmapFont font = new BitmapFontLoader(device).Load("font", CreateAssets(Kerned).BitmapFontParts());
        using Renderer2D renderer = new(device);
        Vector2 origin = new(8, 12);
        TextLayout layout = font.CreateLayout("A\U00020000\r\nA\n\U00020000", 2);
        using (RenderFrame frame = renderer.BeginFrame(128, 128))
        using (RenderPass pass = frame.BeginPass(frame.Output, ClearColor.Transparent))
        {
            TextPen pen = pass.CreateCanvas().CreateTextPen(font, origin, 2);
            pen.Write("A");
            pen.Write("");
            pen.Write("\U00020000\r", new Vector4(1, 0, 0, 1));
            pen.Write("\nA");
            pen.NewLine();
            pen.Write("\U00020000");
            Assert.AreEqual(new Vector2(25, 60), pen.Size);
            Assert.AreEqual(new Vector2(26, 52), pen.Position);
            Assert.AreEqual(layout.InkBounds, pen.InkBounds);
            Assert.AreEqual(layout.Size, pen.Size);
            Assert.AreEqual(layout.EndOffset + origin, pen.Position);
        }
        var vertices = MemoryMarshal.Cast<byte, VertexPositionTextureColor>(backend.LastBufferUpdate!.Value.Data).ToArray();
        Vector2 kernedTopLeft = new(15f / 64 - 1, 1 - 12f / 64);
        Assert.IsTrue(vertices.Any(vertex => vertex.Position == kernedTopLeft && vertex.Color == new Vector4(1, 0, 0, 1)));
    }

    [TestMethod]
    public void RetainedText_RequiresLivePassAndBorrowedFontOnTheSameDevice()
    {
        RenderingDevice device = new(new FakeRenderingDeviceBackend());
        using BitmapFont font = new BitmapFontLoader(device).Load("font", CreateAssets(Metrics).BitmapFontParts());
        using BitmapFont other = Load(new(), Metrics);
        using Renderer2D renderer = new(device);
        using RenderFrame frame = renderer.BeginFrame(128, 128);
        using RenderPass pass = frame.BeginPass(frame.Output, ClearColor.Transparent);
        Canvas2D canvas = pass.CreateCanvas();
        TextLayout layout = font.CreateLayout("A");
        Assert.ThrowsExactly<ArgumentException>(() => canvas.Text(other.CreateLayout("A"), Vector2.Zero));
        font.Dispose();
        Assert.ThrowsExactly<ObjectDisposedException>(() => canvas.Glyph(layout.Glyphs[0], Vector2.Zero));
        pass.Dispose();
        Assert.ThrowsExactly<ObjectDisposedException>(() => canvas.Text(other.CreateLayout(""), Vector2.Zero));
    }

    [TestMethod]
    [DataRow("kern U+0041 U+0020 NaN")]
    [DataRow("kern U+0041 U+20000 -1")]
    [DataRow("kern U+0041 U+0042 1")]
    public void Load_InvalidKerningReleasesTexture(string record)
    {
        FakeRenderingDeviceBackend backend = new();
        Assert.ThrowsExactly<InvalidDataException>(() => Load(backend, Kerned + "\n" + record));
        Assert.HasCount(1, backend.FreedResources);
    }

    [TestMethod]
    public void Draw_SkipsSpacingAndMissingGlyphsWhenNoFallbackExists()
    {
        FakeRenderingDeviceBackend backend = new();
        RenderingDevice device = new(backend);
        using BitmapFont font = new BitmapFontLoader(device).Load("font", CreateAssets(Metrics).BitmapFontParts());
        using Renderer2D renderer = new(device);
        using (RenderFrame frame = renderer.BeginFrame(128, 128))
        using (RenderPass pass = frame.BeginPass(frame.Output, ClearColor.Transparent))
        {
            pass.CreateCanvas().Text(font, " \U0001F642", Vector2.Zero, Vector4.One);
        }

        Assert.IsFalse(backend.DrawListCalls.Contains("DrawIndexed"));
        Assert.AreEqual(new Vector2(3, 10), font.Measure(" \U0001F642"));
    }

    [TestMethod]
    public void Draw_PlacesSupplementaryGlyphAfterSpaceAndMovesToNextBaseline()
    {
        FakeRenderingDeviceBackend backend = new();
        RenderingDevice device = new(backend);
        using BitmapFont font = new BitmapFontLoader(device).Load("font", CreateAssets(Metrics).BitmapFontParts());
        using Renderer2D renderer = new(device);
        using (RenderFrame frame = renderer.BeginFrame(128, 128))
        using (RenderPass pass = frame.BeginPass(frame.Output, ClearColor.Transparent))
        {
            pass.CreateCanvas().Text(font, " \U00020000\r\nA", new Vector2(16, 8), scale: 2);
        }

        var vertices = MemoryMarshal.Cast<byte, VertexPositionTextureColor>(backend.LastBufferUpdate!.Value.Data.AsSpan()).ToArray();
        Vector2[] positions = vertices.Select(vertex => vertex.Position).Distinct().ToArray();
        CollectionAssert.AreEquivalent(new[]
        {
            Clip(22, 8), Clip(24, 8), Clip(22, 10), Clip(24, 10),
            Clip(16, 28), Clip(18, 28), Clip(16, 30), Clip(18, 30)
        }, positions);
        Assert.IsTrue(vertices.Any(vertex => vertex.Position == Clip(22, 8) && vertex.TextureCoordinate == new Vector2(0.5f, 0)));
        Assert.IsTrue(vertices.Any(vertex => vertex.Position == Clip(16, 28) && vertex.TextureCoordinate == Vector2.Zero));

        static Vector2 Clip(int x, int y) => new(x / 64f - 1, 1 - y / 64f);
    }

    [TestMethod]
    [DataRow("metrics 7 0")]
    [DataRow("metrics 7 10\nU+0041 5 0 -7 1 0 2 1")]
    [DataRow("metrics 7 10\nU+0041 5 0 -7 1 0 1")]
    public void Load_InvalidMetadataReleasesTheUploadedTexture(string body)
    {
        FakeRenderingDeviceBackend backend = new();

        Assert.ThrowsExactly<InvalidDataException>(() => Load(backend, "# salix-font v2\n" + body));

        Assert.HasCount(1, backend.FreedResources);
        Assert.IsNotNull(backend.LastTexture);
    }

    private static BitmapFont Load(FakeRenderingDeviceBackend backend, string metrics)
        => new BitmapFontLoader(new RenderingDevice(backend)).Load("font", CreateAssets(metrics).BitmapFontParts());

    private static MemoryBlobSource<string> CreateAssets(string metrics)
    {
        MemoryBlobSource<string> assets = new();
        // A two-pixel opaque white atlas with one texel per drawable glyph.
        assets.Add("font.png", Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAIAAAABCAYAAAD0In+KAAAAEUlEQVR4nGP8////fwYGBgYAGfgD/g/eHX8AAAAASUVORK5CYII="));
        assets.Add("font.font", System.Text.Encoding.UTF8.GetBytes(metrics));
        return assets;
    }
}
