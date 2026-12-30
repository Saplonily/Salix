namespace Salix.Resource;

/// <summary>A single-result-type cache with the ownership and unloading semantics of <see cref="ContentManager{TKey}"/>.</summary>
public sealed class ResourceCache<TKey, TResource> : IDisposable where TKey : notnull
{
    private readonly ContentManager<TKey> _content;

    public ResourceCache(IResourceLoader<TKey, TResource> loader, Action<TResource>? onUnload = null,
        IEqualityComparer<TKey>? keyComparer = null)
    {
        _content = new(config => config.AddLoader(loader, onUnload), keyComparer);
    }

    public ResourceCache(Func<TKey, TResource> load, Action<TResource>? onUnload = null,
        IEqualityComparer<TKey>? keyComparer = null)
    {
        _content = new(config => config.AddLoader(load, onUnload), keyComparer);
    }

    public TResource GetOrLoad(TKey key) => _content.Load<TResource>(key);
    public bool TryGetLoaded(TKey key, out TResource? resource) => _content.TryGetLoaded(key, out resource);
    public bool Unload(TKey key) => _content.Unload(key);
    public void UnloadAll() => _content.UnloadAll();
    public void Dispose() => _content.Dispose();
}
