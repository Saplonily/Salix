using System.Numerics;

namespace Salix.Rendering;

/// <summary>Provides ordered drawing operations for canvas contexts.</summary>
public static class Canvas2DExtensions
{
    public static void Text(this Canvas2D canvas, BitmapFont font, string text, Vector2 position, Vector4? tint = null,
        float scale = 1, CanvasMaterial? material = null)
    {
        TextPen pen = canvas.CreateTextPen(font, position, scale, material);
        pen.Write(text, tint);
    }

    /// <summary>Draws a prepared layout with its first line's top left at the given position.</summary>
    public static void Text(this Canvas2D canvas, TextLayout layout, Vector2 position, Vector4? tint = null,
        CanvasMaterial? material = null)
    {
        canvas.RequireActive();
        ArgumentNullException.ThrowIfNull(layout);
        foreach (TextGlyph glyph in layout.Glyphs)
            canvas.Glyph(glyph, position + glyph.Position, tint, material);
    }

    /// <summary>Starts a pen for consecutive writes in the current pass. Keep the font alive through the pass.</summary>
    public static TextPen CreateTextPen(this Canvas2D canvas, BitmapFont font, Vector2 position,
        float scale = 1, CanvasMaterial? material = null)
    {
        canvas.RequireActive();
        ArgumentNullException.ThrowIfNull(font);
        return new TextPen(canvas, font, position, scale, material);
    }

    /// <summary>Draws a glyph at the specified top left without adding its layout position.</summary>
    public static void Glyph(this Canvas2D canvas, TextGlyph glyph, Vector2 position, Vector4? tint = null,
        CanvasMaterial? material = null)
        => canvas.Sprite(glyph.Region, position, glyph.Size, tint ?? Vector4.One, material: material);
}
