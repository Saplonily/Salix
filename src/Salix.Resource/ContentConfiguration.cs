using Salix.IO;

namespace Salix.Resource;

/// <summary>Registers one loader per result type during content manager construction.</summary>
public sealed class ContentConfiguration<TKey> where TKey : notnull
{
    private Dictionary<Type, Func<TKey, ContentEntry>>? _loaders = [];

    internal ContentConfiguration() { }

    public ContentConfiguration<TKey> AddLoader<T>(IResourceLoader<TKey, T> loader, Action<T>? onUnload = null)
    {
        ArgumentNullException.ThrowIfNull(loader);
        return AddLoader(loader.Load, onUnload);
    }

    public ContentConfiguration<TKey> AddLoader<T>(Func<TKey, T> load, Action<T>? onUnload = null)
        => Register(load, onUnload, replace: false);

    /// <summary>Binds a borrowed source to a loader whose blob keys may differ from the logical keys.</summary>
    public ContentConfiguration<TKey> AddLoader<TBlobKey, T>(IBlobSource<TBlobKey> source,
        Func<TKey, IBlobSource<TBlobKey>, T> load, Action<T>? onUnload = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(load);
        return AddLoader(key => load(key, source), onUnload);
    }

    public ContentConfiguration<TKey> ReplaceLoader<T>(IResourceLoader<TKey, T> loader, Action<T>? onUnload = null)
    {
        ArgumentNullException.ThrowIfNull(loader);
        return ReplaceLoader(loader.Load, onUnload);
    }

    public ContentConfiguration<TKey> ReplaceLoader<T>(Func<TKey, T> load, Action<T>? onUnload = null)
        => Register(load, onUnload, replace: true);

    public ContentConfiguration<TKey> ReplaceLoader<TBlobKey, T>(IBlobSource<TBlobKey> source,
        Func<TKey, IBlobSource<TBlobKey>, T> load, Action<T>? onUnload = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(load);
        return ReplaceLoader(key => load(key, source), onUnload);
    }

    private ContentConfiguration<TKey> Register<T>(Func<TKey, T> load, Action<T>? onUnload, bool replace)
    {
        ArgumentNullException.ThrowIfNull(load);
        var loaders = _loaders ?? throw new InvalidOperationException(SR.ConfigurationClosed);
        if (loaders.ContainsKey(typeof(T)) != replace)
        {
            throw new InvalidOperationException(replace
                ? SR.LoaderNotRegistered(typeof(T)) : SR.LoaderAlreadyRegistered(typeof(T)));
        }

        loaders[typeof(T)] = key => new ContentEntry<T>(load(key), onUnload);
        return this;
    }

    internal Dictionary<Type, Func<TKey, ContentEntry>> Finish()
    {
        var loaders = _loaders!;
        _loaders = null;
        return loaders;
    }
}
