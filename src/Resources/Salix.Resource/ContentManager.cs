namespace Salix.Resource;

/// <summary>Synchronously loads and owns resources for one lifetime. Not thread-safe.</summary>
/// <remarks>
/// Keep borrowed sources and loader dependencies available through disposal. Loaded resources may reopen streams.
/// An explicit unload callback replaces default IDisposable disposal.
/// </remarks>
public sealed class ContentManager<TKey> : IDisposable where TKey : notnull
{
    private readonly Dictionary<Type, Func<TKey, ContentEntry>> _loaders;
    private readonly Dictionary<TKey, ContentEntry> _loaded;
    private readonly HashSet<TKey> _loading;
    private readonly List<ContentEntry> _owned = [];
    private bool _disposed;

    public ContentManager(Action<ContentConfiguration<TKey>> configure, IEqualityComparer<TKey>? keyComparer = null)
    {
        ArgumentNullException.ThrowIfNull(configure);
        ContentConfiguration<TKey> configuration = new();
        configure(configuration);
        _loaders = configuration.Finish();
        _loaded = new(keyComparer);
        _loading = new(keyComparer);
    }

    /// <summary>Returns the cached resource or loads it once. A key has one result type until unloaded.</summary>
    public T Load<T>(TKey key)
    {
        if (TryGetLoaded(key, out T? value))
        {
            return value!;
        }

        if (!_loaders.TryGetValue(typeof(T), out var load))
        {
            throw new InvalidOperationException(SR.LoaderNotRegistered(typeof(T)));
        }
        if (!_loading.Add(key))
        {
            throw new InvalidOperationException(SR.RecursiveLoad(key));
        }

        try
        {
            var entry = (ContentEntry<T>)load(key);
            _loaded.Add(key, entry);
            return entry.Value;
        }
        finally
        {
            _loading.Remove(key);
        }
    }

    public T Load<T>(Asset<TKey, T> asset) => Load<T>(asset.Key);

    /// <summary>Looks up a resource without loading it. A different result type for a loaded key is an error.</summary>
    public bool TryGetLoaded<T>(TKey key, out T? resource)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!_loaded.TryGetValue(key, out var entry))
        {
            resource = default;
            return false;
        }
        if (entry is not ContentEntry<T> typed)
        {
            throw new InvalidOperationException(SR.ResourceTypeMismatch(key, entry.ResourceType, typeof(T)));
        }

        resource = typed.Value;
        return true;
    }

    /// <summary>Takes ownership without caching. The instance is released on UnloadAll or Dispose.</summary>
    public T Own<T>(T resource, Action<T>? onUnload = null)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(resource);
        _owned.Add(new ContentEntry<T>(resource, onUnload));
        return resource;
    }

    /// <summary>Forgets the key and its type before releasing the resource.</summary>
    public bool Unload(TKey key)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!_loaded.Remove(key, out var entry))
        {
            return false;
        }
        entry.Release();
        return true;
    }

    /// <summary>Detaches all resources before releasing them. Resources added by callbacks belong to the next batch.</summary>
    /// <exception cref="AggregateException">One or more releases failed. All were attempted.</exception>
    public void UnloadAll()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ReleaseAll();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }
        if (_loading.Count != 0)
        {
            throw new InvalidOperationException(SR.DisposeDuringLoad);
        }
        _disposed = true;
        ReleaseAll();
    }

    private void ReleaseAll()
    {
        ContentEntry[] batch = [.. _owned, .. _loaded.Values];
        _owned.Clear();
        _loaded.Clear();

        List<Exception>? failures = null;
        foreach (var entry in batch)
        {
            try
            {
                entry.Release();
            }
            catch (Exception ex)
            {
                (failures ??= []).Add(ex);
            }
        }
        if (failures is not null)
        {
            throw new AggregateException(failures);
        }
    }
}
