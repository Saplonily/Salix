using Salix;

namespace Salix.Resource;

/// <summary>
/// A single texture holding many small sprites, addressed by name. It owns the backing <see cref="Texture2D"/>; disposing
/// the atlas disposes the texture. Regions come from the text sidecar written by the offline atlas generator.
/// </summary>
public sealed class TextureAtlas : IDisposable
{
    private readonly Dictionary<string, TextureAtlasRegion> _regions;

    public TextureAtlas(Texture2D texture, Dictionary<string, TextureAtlasRegion> regions)
    {
        ArgumentNullException.ThrowIfNull(texture);
        ArgumentNullException.ThrowIfNull(regions);

        Texture = texture;
        _regions = regions;
    }

    /// <summary>Atlas texture; sample it with the regions' normalized coordinates.</summary>
    public Texture2D Texture { get; }

    /// <summary>Width of the atlas in pixels.</summary>
    public int Width => Texture.Width;

    /// <summary>Height of the atlas in pixels.</summary>
    public int Height => Texture.Height;

    /// <summary>Returns whether <paramref name="name"/> has a region in this atlas.</summary>
    public bool Contains(string name) => _regions.ContainsKey(name);

    /// <summary>Looks up the region for <paramref name="name"/>.</summary>
    public bool TryGetRegion(string name, out TextureAtlasRegion region) => _regions.TryGetValue(name, out region);

    /// <summary>Returns the region for <paramref name="name"/> or throws when it is missing.</summary>
    public TextureAtlasRegion GetRegion(string name)
        => _regions.TryGetValue(name, out TextureAtlasRegion region)
            ? region
            : throw new KeyNotFoundException(SR.AtlasRegionMissing(name));

    public void Dispose() => Texture.Dispose();
}
