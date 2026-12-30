using System.Diagnostics.CodeAnalysis;

namespace Salix.Rendering;

/// <summary>Owns the textures for a collection of named sprites. Aliases return the same instance as their target.</summary>
public sealed class SpriteSet : IDisposable
{
    private readonly Dictionary<string, Sprite> _sprites;
    private readonly List<Texture2D> _textures;

    internal SpriteSet(Dictionary<string, Sprite> sprites, List<Texture2D> textures)
    {
        _sprites = sprites;
        _textures = textures;
    }

    /// <summary>Number of names, including aliases.</summary>
    public int Count => _sprites.Count;
    public IEnumerable<string> Names => _sprites.Keys;
    public Sprite this[string name] => _sprites[name];

    public bool Contains(string name) => _sprites.ContainsKey(name);

    public bool TryGet(string name, [NotNullWhen(true)] out Sprite? sprite) => _sprites.TryGetValue(name, out sprite);

    public void Dispose()
    {
        foreach (Texture2D texture in _textures)
        {
            texture.Dispose();
        }
    }
}
