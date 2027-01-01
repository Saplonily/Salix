using System.Drawing;
using System.Numerics;
using Salix.Rendering;

namespace Salix.Sample.Text;

internal sealed class TextShowcase
{
    internal const float Duration = 6;
    private static readonly Vector4 Mint = new(0.12f, 0.91f, 0.74f, 1);
    private static readonly Vector4 Lilac = new(0.50f, 0.36f, 1, 1);
    private static readonly Vector4 Coral = new(1, 0.26f, 0.43f, 1);
    private static readonly Vector4 Gold = new(1, 0.68f, 0.19f, 1);
    private static readonly Vector4 Muted = new(0.35f, 0.42f, 0.57f, 1);
    private static readonly Vector4 Rule = new(0.05f, 0.066f, 0.11f, 1);
    private static readonly CanvasMaterial Smooth = CanvasMaterial.Default.WithSampler(SamplerState.LinearClamp);

    private readonly BitmapFont _font;
    private readonly TextLayout _title;
    private readonly TextLayout _greeting;
    private readonly TextLayout _charge;
    private readonly TextLayout _typewriterLabel;
    private readonly TextLayout _chargeLabel;
    private readonly TextLayout _rewardLabel;

    internal TextShowcase(BitmapFont font, BitmapFont headline)
    {
        _font = font;
        _title = headline.CreateLayout("Type in motion");
        _greeting = font.CreateLayout("Hello, world!\n你好，世界！");
        _charge = headline.CreateLayout("POWER UP", 60 / headline.LineHeight);
        float labelScale = 22 / font.LineHeight;
        _typewriterLabel = font.CreateLayout("01   TYPEWRITER\nTextLayout.Glyphs", labelScale);
        _chargeLabel = font.CreateLayout("02   CLIPPED FILL\nCanvas2D.Clipped", labelScale);
        _rewardLabel = font.CreateLayout("03   COLOR RUNS\nTextPen.Write", labelScale);
    }

    internal void Draw(Canvas2D canvas, float seconds, bool paused, bool guides)
    {
        canvas = canvas.WithMaterial(Smooth);
        DrawHeader(canvas, paused, guides);
        DrawTitle(canvas, seconds, guides);

        canvas.Rectangle(new RectangleF(0, 254, TextApplication.DesignWidth, 246), new Vector4(0.012f, 0.017f, 0.036f, 1));
        canvas.Line(new(32, 254), new(928, 254), Rule);
        canvas.Line(new(330, 285), new(330, 464), Rule);
        canvas.Line(new(630, 285), new(630, 464), Rule);
        DrawTypewriter(canvas.Translated(180, 370), seconds, guides);
        DrawCharge(canvas.Translated(480, 370), seconds, guides);
        DrawReward(canvas.Translated(780, 370), seconds, guides);
    }

    private void DrawHeader(Canvas2D canvas, bool paused, bool guides)
    {
        canvas.Line(new(34, 39), new(41, 19), Mint, 5);
        canvas.Line(new(44, 39), new(51, 19), Lilac, 5);
        canvas.Line(new(54, 39), new(61, 19), Coral, 5);
        canvas.Text(_font, "SALIX  /  TEXT LAB", new Vector2(76, 16), scale: 24 / _font.LineHeight);

        Key(527, "SPACE ", paused ? "Resume" : "Pause");
        Key(666, "R ", "Replay");
        Key(766, "G ", "Guides", guides);
        Key(869, "ESC ", "Exit");

        void Key(float x, string key, string action, bool active = false)
        {
            TextPen pen = canvas.CreateTextPen(_font, new Vector2(x, 16), 23 / _font.LineHeight);
            pen.Write(key, Mint);
            pen.Write(action, active ? Gold : Muted);
        }
    }

    private void DrawTitle(Canvas2D canvas, float seconds, bool guides)
    {
        float phase = seconds / Duration * MathF.Tau;
        Vector2 origin = new Vector2(480, 131) - _title.Size * 0.5f;
        Canvas2D title = canvas.Translated(origin);
        foreach (TextGlyph glyph in _title.Glyphs)
        {
            float x = glyph.Position.X / _title.Size.X;
            float wave = x * MathF.Tau * 1.5f - phase * 2;
            float offset = guides ? 0 : 12 * MathF.Sin(wave);
            float angle = guides ? 0 : 0.09f * MathF.Cos(wave);
            Vector2 pivot = glyph.Size * 0.5f;
            Canvas2D letter = title.Translated(glyph.Position + pivot + new Vector2(0, offset)).Rotated(angle);
            Vector4 color = x < 0.5f ? Vector4.Lerp(Mint, Lilac, x * 2) : Vector4.Lerp(Lilac, Coral, x * 2 - 1);
            if (!guides) letter.Glyph(glyph, new Vector2(3, 6) - pivot, new Vector4(0.065f, 0.04f, 0.2f, 1));
            letter.Glyph(glyph, -pivot, color);
        }

        if (guides)
        {
            DrawGuides(title, _title);
            TextPen legend = canvas.CreateTextPen(_font, new Vector2(327, 216), 22 / _font.LineHeight);
            legend.Write("Size       ", Mint);
            legend.Write("InkBounds       ", Coral);
            legend.Write("Baseline       ", Gold);
            legend.Write("EndOffset", Lilac);
        }
        else
        {
            float pulse = 2 * MathF.Sin(phase * 3);
            Spark(canvas, new(87, 151), 15 + pulse, Mint);
            Spark(canvas, new(109, 112), 6 - pulse, Lilac);
            Spark(canvas, new(876, 116), 15 - pulse, Coral);
            Spark(canvas, new(851, 155), 6 + pulse, Gold);
            canvas.Text(_font, "Canvas2D.Glyph", new Vector2(423, 216), Muted, 22 / _font.LineHeight);
        }
    }

    private void DrawTypewriter(Canvas2D canvas, float seconds, bool guides)
    {
        DrawLabel(canvas, _typewriterLabel, Mint);
        Canvas2D text = canvas.Translated(-_greeting.Size * 0.5f);
        int visible = Math.Min((int)(seconds * 7), _greeting.Glyphs.Length);
        foreach (TextGlyph glyph in _greeting.Glyphs[..visible])
            text.Glyph(glyph, glyph.Position);

        Vector2 caret = _greeting.EndOffset;
        if (visible < _greeting.Glyphs.Length)
        {
            TextLine line = _greeting.Lines[visible < _greeting.Lines[0].GlyphCount ? 0 : 1];
            caret = new Vector2(_greeting.Glyphs[visible].Position.X, line.Baseline - _font.Ascent);
        }
        if (visible < _greeting.Glyphs.Length || seconds % 1 < 0.5f)
            text.Rectangle(caret + new Vector2(2, 9), new Vector2(2, 32), Mint);
        if (guides) DrawGuides(text, _greeting);
    }

    private void DrawCharge(Canvas2D canvas, float seconds, bool guides)
    {
        DrawLabel(canvas, _chargeLabel, Lilac);
        float progress = 0.5f - 0.5f * MathF.Cos(MathF.Tau * seconds / Duration);
        float width = _charge.Size.X;
        Canvas2D text = canvas.Translated(-width / 2, -40);
        text.Text(_charge, Vector2.Zero, new Vector4(0.10f, 0.09f, 0.19f, 1));
        Canvas2D fill = text.Clipped(new RectangleF(0, 0, width * progress, _charge.Size.Y));
        fill.Text(_charge, Vector2.Zero, Lilac);
        text.Rectangle(new RectangleF(0, 67, width, 5), Rule);
        text.Rectangle(new RectangleF(0, 67, width * progress, 5), Lilac);
        if (guides) DrawGuides(text, _charge);
    }

    private void DrawReward(Canvas2D canvas, float seconds, bool guides)
    {
        DrawLabel(canvas, _rewardLabel, Gold);
        TextPen pen = canvas.CreateTextPen(_font, new Vector2(-96, -48));
        pen.Write("AVA", Gold);
        pen.Write("TAR");
        pen.Write("  Lv.8", Muted);
        pen.NewLine();
        pen.Write("+128 ", Mint);
        pen.Write("XP");
        Spark(canvas, pen.Position + new Vector2(24, 26), 10 + 3 * MathF.Sin(seconds * MathF.Tau), Gold);
        if (guides)
        {
            Canvas2D local = canvas.Translated(pen.Origin);
            local.RectangleOutline(new RectangleF(0, 0, pen.Size.X, pen.Size.Y), Mint);
            local.RectangleOutline(pen.InkBounds, Coral);
        }
    }

    private static void DrawLabel(Canvas2D canvas, TextLayout label, Vector4 accent)
    {
        CenterLine(label.Lines[0], -78, accent);
        CenterLine(label.Lines[1], 86, Muted);

        void CenterLine(TextLine line, float baseline, Vector4 color)
        {
            Vector2 origin = new(-line.Width / 2, baseline - line.Baseline);
            foreach (TextGlyph glyph in label.Glyphs.Slice(line.GlyphStart, line.GlyphCount))
                canvas.Glyph(glyph, origin + glyph.Position, color);
        }
    }

    private static void DrawGuides(Canvas2D canvas, TextLayout layout)
    {
        canvas.RectangleOutline(new RectangleF(0, 0, layout.Size.X, layout.Size.Y), Mint);
        canvas.RectangleOutline(layout.InkBounds, Coral);
        foreach (TextLine line in layout.Lines)
            canvas.Line(new(0, line.Baseline), new(line.Width, line.Baseline), Gold);
        canvas.Rectangle(layout.EndOffset - new Vector2(3), new Vector2(6), Lilac);
    }

    private static void Spark(Canvas2D canvas, Vector2 center, float radius, Vector4 color)
    {
        Canvas2D star = canvas.Translated(center).Scaled(radius);
        for (int i = 0; i < 4; i++)
        {
            star.Triangle(new(-0.21f, -0.21f), new(0, -1), new(0.21f, -0.21f), color);
            star = star.Rotated(MathF.PI / 2);
        }
        star.Rectangle(new RectangleF(-0.21f, -0.21f, 0.42f, 0.42f), color);
    }
}
