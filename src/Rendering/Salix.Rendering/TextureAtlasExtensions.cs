using Salix.Resource;

namespace Salix.Rendering;

/// <summary>Resolves named atlas entries into reusable drawing views.</summary>
public static class TextureAtlasExtensions
{
    /// <summary>Returns a region borrowing the atlas texture. A missing name throws <see cref="KeyNotFoundException"/>.</summary>
    public static TextureRegion GetTextureRegion(this TextureAtlas atlas, string name)
    {
        ArgumentNullException.ThrowIfNull(atlas);
        return new TextureRegion(atlas.Texture, atlas.GetRegion(name));
    }

    /// <summary>Returns false when the name is absent from the atlas.</summary>
    public static bool TryGetTextureRegion(this TextureAtlas atlas, string name, out TextureRegion sprite)
    {
        ArgumentNullException.ThrowIfNull(atlas);
        if (!atlas.TryGetRegion(name, out TextureAtlasRegion region))
        {
            sprite = default;
            return false;
        }

        sprite = new TextureRegion(atlas.Texture, region);
        return true;
    }
}
