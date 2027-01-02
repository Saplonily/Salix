using System.Numerics;

namespace Salix.Rendering;

/// <summary>A whole logical image borrowed from a sprite set. Keep the set alive through drawing.</summary>
public sealed class Sprite
{
    internal TextureRegion Region { get; }

    public int Width => Region.Width;
    public int Height => Region.Height;
    public Vector2 Size => Region.Size;

    internal Sprite(TextureRegion region)
    {
        Region = region;
    }
}
