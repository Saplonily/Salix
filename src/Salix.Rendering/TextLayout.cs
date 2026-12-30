using System.Drawing;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;

namespace Salix.Rendering;

/// <summary>Immutable, scaled positions relative to the first line's top left. The font must outlive drawing.</summary>
public sealed class TextLayout
{
    private readonly List<TextLine> _lines = [];
    private readonly List<TextGlyph> _glyphs;

    public BitmapFont Font { get; }
    public float Scale { get; }
    public Vector2 Size { get; }

    /// <summary>Union of the visible glyph rectangles, or empty if there are none.</summary>
    public RectangleF InkBounds { get; }

    /// <summary>The final line's advance and its top, not the maximum line width and total height.</summary>
    public Vector2 EndOffset { get; }
    public ReadOnlySpan<TextLine> Lines => CollectionsMarshal.AsSpan(_lines);
    public ReadOnlySpan<TextGlyph> Glyphs => CollectionsMarshal.AsSpan(_glyphs);

    internal TextLayout(BitmapFont font, string text, float scale)
    {
        BitmapFont.Layout layout = new(font, scale);
        Font = font;
        Scale = scale;
        _glyphs = new(text.Length);
        int index = 0, lineStart = 0, glyphStart = 0;
        foreach (Rune rune in text.EnumerateRunes())
        {
            if (rune.Value is '\r' or '\n')
            {
                if (layout.StartsNewLine(rune)) FinishLine();
                lineStart = index + 1;
            }
            if (layout.TryPlace(rune, index, out TextGlyph glyph)) _glyphs.Add(glyph);
            index += rune.Utf16SequenceLength;
        }
        if (text.Length != 0) FinishLine();
        Size = layout.Size;
        EndOffset = layout.EndOffset;
        InkBounds = layout.InkBounds;

        void FinishLine()
        {
            _lines.Add(new TextLine(lineStart, index - lineStart, glyphStart, _glyphs.Count - glyphStart,
                layout.EndOffset.X, layout.Baseline));
            glyphStart = _glyphs.Count;
        }
    }
}
