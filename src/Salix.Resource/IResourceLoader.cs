namespace Salix.Resource;

/// <summary>Builds resources from logical keys using the loader's own dependencies.</summary>
public interface IResourceLoader<in TKey, out TResource>
{
    /// <summary>Loads the asset addressed by <paramref name="key"/> and transfers ownership to the caller.</summary>
    TResource Load(TKey key);
}
