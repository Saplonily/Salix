namespace Salix.Resource;

/// <summary>A logical key paired with the type to load. Does not load or own the resource.</summary>
public readonly record struct Asset<TKey, TResource> where TKey : notnull
{
    public TKey Key { get; }

    public Asset(TKey key)
    {
        ArgumentNullException.ThrowIfNull(key);
        Key = key;
    }
}
