namespace Salix.IO;

/// <summary>Provides reading, implementation and composition helpers for borrowed blob sources.</summary>
public static partial class BlobSource
{
    /// <summary>Opens a caller-owned stream or throws <see cref="BlobNotFoundException"/> if the blob is missing.</summary>
    public static Stream OpenRead<TKey>(this IBlobSource<TKey> source, TKey key)
    {
        ArgumentNullException.ThrowIfNull(source);
        return source.TryOpenRead(key, out Stream? stream) ? stream : throw new BlobNotFoundException(key);
    }

    /// <summary>Implements an existence check by opening and disposing the stream.</summary>
    public static bool ExistsViaOpen<TKey>(IBlobSource<TKey> source, TKey key)
    {
        ArgumentNullException.ThrowIfNull(source);
        bool found = source.TryOpenRead(key, out Stream? stream);
        stream?.Dispose();
        return found;
    }

    /// <summary>Implements a whole-blob read by copying and disposing the opened stream.</summary>
    public static byte[] ReadAllBytesViaStream<TKey>(IBlobSource<TKey> source, TKey key)
    {
        using Stream stream = source.OpenRead(key);
        using MemoryStream bytes = new();
        stream.CopyTo(bytes);
        return bytes.ToArray();
    }

    /// <summary>Translates every requested key before reading. Mapping failures are not misses.</summary>
    public static IBlobSource<TNewKey> MapKeys<TKey, TNewKey>(this IBlobSource<TKey> source, Func<TNewKey, TKey> map)
        => new MappedSource<TNewKey, TKey>(source, map);

    /// <summary>Translates every requested key before reading. Mapping failures are not misses.</summary>
    public static IAsyncBlobSource<TNewKey> MapKeys<TKey, TNewKey>(this IAsyncBlobSource<TKey> source, Func<TNewKey, TKey> map)
        => new AsyncMappedSource<TNewKey, TKey, IAsyncBlobSource<TKey>>(source, map);

    /// <summary>Reads each blob from the first source that has it, in argument order.</summary>
    public static IBlobSource<TKey> Overlay<TKey>(params IBlobSource<TKey>[] sources)
        => new OverlaySource<TKey>(sources);

    /// <summary>Reads each blob from the first source that has it, in argument order.</summary>
    public static IAsyncBlobSource<TKey> Overlay<TKey>(params IAsyncBlobSource<TKey>[] sources)
        => new AsyncOverlaySource<TKey, IAsyncBlobSource<TKey>>(sources);
}
