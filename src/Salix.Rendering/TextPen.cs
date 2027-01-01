using System.Drawing;
using System.Numerics;
using System.Text;

namespace Salix.Rendering;

/// <summary>Writes consecutive runs in the current pass, preserving kerning and CRLF across writes.</summary>
public ref struct TextPen
{
    private readonly Canvas2D _canvas;
    private readonly CanvasMaterial? _material;
    private BitmapFont.Layout _layout;

    public readonly Vector2 Origin { get; }

    /// <summary>The current advance at the top of the current line, in canvas coordinates.</summary>
    public readonly Vector2 Position => Origin + _layout.EndOffset;
    public readonly Vector2 Size => _layout.Size;

    /// <summary>Bounds of the glyph rectangles relative to the pen origin.</summary>
    public readonly RectangleF InkBounds => _layout.InkBounds;

    internal TextPen(Canvas2D canvas, BitmapFont font, Vector2 position, float scale, CanvasMaterial? material)
    {
        _canvas = canvas;
        _material = material;
        _layout = new BitmapFont.Layout(font, scale);
        Origin = position;
    }

    public void Write(string text, Vector4? tint = null)
    {
        _canvas.RequireActive();
        ArgumentNullException.ThrowIfNull(text);
        foreach (Rune rune in text.EnumerateRunes())
        {
            if (_layout.TryPlace(rune, 0, out TextGlyph glyph))
                _canvas.Glyph(glyph, Origin + glyph.Position, tint, _material);
        }
    }

    public void NewLine()
    {
        _canvas.RequireActive();
        _layout.NewLine();
    }
}
