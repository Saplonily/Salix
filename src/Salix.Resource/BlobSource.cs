using System.Diagnostics.CodeAnalysis;

namespace Salix.Resource;

/// <summary>Composes borrowed blob sources without taking ownership of them.</summary>
public static partial class BlobSource
{
    /// <summary>Translates every requested key before reading. Mapping failures are not misses.</summary>
    public static IBlobSource<TNewKey> MapKeys<TKey, TNewKey>(this IBlobSource<TKey> source, Func<TNewKey, TKey> map)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(map);
        return new MappedSource<TNewKey, TKey>(source, map);
    }

    /// <summary>Reads each blob from the first source that has it, in argument order.</summary>
    public static IBlobSource<TKey> Overlay<TKey>(params IBlobSource<TKey>[] sources)
    {
        ArgumentNullException.ThrowIfNull(sources);
        foreach (var source in sources)
        {
            ArgumentNullException.ThrowIfNull(source);
        }
        return new OverlaySource<TKey>([.. sources]);
    }

}
