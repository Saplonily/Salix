using Salix;

namespace Salix.Resource;

/// <summary>Pixel rectangle of one entry inside a <see cref="TextureAtlas"/>.</summary>
public readonly record struct TextureAtlasRegion(int X, int Y, int Width, int Height)
{
    /// <summary>Normalized left edge, computed against an atlas of the given width.</summary>
    public float Left(int atlasWidth) => X / (float)atlasWidth;

    /// <summary>Normalized top edge, computed against an atlas of the given height.</summary>
    public float Top(int atlasHeight) => Y / (float)atlasHeight;

    /// <summary>Normalized right edge, computed against an atlas of the given width.</summary>
    public float Right(int atlasWidth) => (X + Width) / (float)atlasWidth;

    /// <summary>Normalized bottom edge, computed against an atlas of the given height.</summary>
    public float Bottom(int atlasHeight) => (Y + Height) / (float)atlasHeight;
}

