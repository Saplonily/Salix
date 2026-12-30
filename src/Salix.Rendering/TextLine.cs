namespace Salix.Rendering;

/// <summary>A line's UTF-16 range excluding its terminator, visible glyph range, advance and layout-relative baseline.</summary>
public readonly struct TextLine
{
    public int TextStart { get; }
    public int TextLength { get; }
    public int GlyphStart { get; }
    public int GlyphCount { get; }
    public float Width { get; }
    public float Baseline { get; }

    internal TextLine(int textStart, int textLength, int glyphStart, int glyphCount, float width, float baseline)
    {
        TextStart = textStart;
        TextLength = textLength;
        GlyphStart = glyphStart;
        GlyphCount = glyphCount;
        Width = width;
        Baseline = baseline;
    }
}
