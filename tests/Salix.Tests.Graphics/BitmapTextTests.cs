using System.Numerics;
using Salix.IO;
using Salix.Rendering;
using Salix.Resource;

namespace Salix.Tests.Graphics;

[TestClass]
[GraphicsEnvironment]
public sealed class BitmapTextTests
{
    [TestMethod]
    [DynamicData(nameof(BackendCases.All), typeof(BackendCases))]
    public void KernedText_MatchesAcrossImmediateRetainedAndSplitDraws(string backend)
    {
        using BackendSession session = BackendSession.Start(backend, 256, 160);
        FileSystemBlobSource assets = new(Path.Combine(AppContext.BaseDirectory, "Content"));
        using ContentManager<string> content = new(config => config.UseRendering2D(session.Device, assets));
        BitmapFont font = content.Load<BitmapFont>("ui");
        using Renderer2D renderer = new(session.Device);
        const string text = "To 你好\r\nAV";
        const float scale = 1.25f;
        Vector2 origin = new(9, 4);
        TextLayout layout = font.CreateLayout(text, scale);
        Assert.IsTrue(font.Measure("To").X < font.Measure("T").X + font.Measure("o").X);

        RenderedImage expected = Draw(canvas => canvas.Text(font, text, origin, scale: scale));
        RenderedImage retained = Draw(canvas => canvas.Text(layout, origin));
        RenderedImage split = Draw(canvas =>
        {
            TextPen pen = canvas.CreateTextPen(font, origin, scale);
            pen.Write("T");
            pen.Write("o 你好\r");
            pen.Write("\nA");
            pen.Write("V");
        });
        RenderedImage individual = Draw(canvas =>
        {
            foreach (TextGlyph glyph in layout.Glyphs)
                canvas.Glyph(glyph, origin + glyph.Position);
        });
        CollectionAssert.AreEqual(expected.Pixels, retained.Pixels);
        CollectionAssert.AreEqual(expected.Pixels, split.Pixels);
        CollectionAssert.AreEqual(expected.Pixels, individual.Pixels);

        RenderedImage Draw(Action<Canvas2D> draw) => session.RenderAndCapture((device, width, height) =>
        {
            using RenderFrame frame = renderer.BeginFrame(width, height);
            using RenderPass pass = frame.BeginPass(frame.Output, ClearColor.Transparent);
            draw(pass.CreateCanvas().Translated(5, 3).WithOpacity(0.8f));
        });
    }

    [TestMethod]
    [DynamicData(nameof(BackendCases.All), typeof(BackendCases))]
    public void BuiltFont_RendersChineseWithCoverageAndMeasuresUnicodeLines(string backend)
    {
        using BackendSession session = BackendSession.Start(backend, 256, 160);
        FileSystemBlobSource assets = new(Path.Combine(AppContext.BaseDirectory, "Content"));
        using ContentManager<string> content = new(config => config.UseRendering2D(session.Device, assets));
        BitmapFont font = content.Load<BitmapFont>("ui");
        using Renderer2D renderer = new(session.Device);

        Assert.AreEqual(Vector2.Zero, font.Measure(""));
        Assert.IsGreaterThan(0f, font.Measure(" ").X);
        Assert.AreEqual(font.Measure("?"), font.Measure("\U0001F642"));
        Assert.AreEqual(new Vector2(MathF.Max(font.Measure("你").X, font.Measure("好").X), 2 * font.LineHeight),
            font.Measure("你\r\n好"));

        RenderedImage chinese = Draw("你好");
        RenderedImage replacement = Draw("??");
        Assert.IsGreaterThan(0, ImageComparison.Compare(chinese, replacement, channelTolerance: 6).DifferingPixels);

        int covered = 0;
        int antialiased = 0;
        for (int y = 0; y < chinese.Height; y++)
        {
            for (int x = 0; x < chinese.Width; x++)
            {
                var (red, _, _, _) = chinese.GetPixel(x, y);
                if (red > 0) covered++;
                if (red is > 0 and < 255) antialiased++;
            }
        }

        Assert.IsGreaterThan(0, covered, "The glyphs should cover pixels.");
        Assert.IsGreaterThan(0, antialiased, "Glyph edges should retain fractional coverage.");
        PixelAssert.Matches(chinese, 0, 0, 0, 0, 0, "background outside the text");

        RenderedImage Draw(string text) => session.RenderAndCapture((device, width, height) =>
        {
            using RenderFrame frame = renderer.BeginFrame(width, height);
            using RenderPass pass = frame.BeginPass(frame.Output, new ClearColor(0, 0, 0, 1));
            pass.CreateCanvas().Text(font, text, new Vector2(8, 8), Color.White);
        });
    }
}
