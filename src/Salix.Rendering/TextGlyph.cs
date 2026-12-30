using System.Numerics;

namespace Salix.Rendering;

/// <summary>A visible glyph, its original UTF-16 range and its scaled rectangle relative to the layout origin.</summary>
public readonly struct TextGlyph
{
    public int TextStart { get; }
    public int TextLength { get; }
    public Vector2 Position { get; }
    public Vector2 Size { get; }
    internal TextureRegion Region { get; }

    internal TextGlyph(int textStart, int textLength, Vector2 position, Vector2 size, TextureRegion region)
    {
        TextStart = textStart;
        TextLength = textLength;
        Position = position;
        Size = size;
        Region = region;
    }
}
