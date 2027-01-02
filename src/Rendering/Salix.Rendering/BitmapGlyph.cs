using System.Numerics;

namespace Salix.Rendering;

internal readonly struct BitmapGlyph
{
    public float Advance { get; }
    public Vector2 Offset { get; }
    public TextureRegion? Region { get; }

    public BitmapGlyph(float advance, Vector2 offset, TextureRegion? region)
    {
        Advance = advance;
        Offset = offset;
        Region = region;
    }
}
