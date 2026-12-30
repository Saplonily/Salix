using System.Diagnostics.CodeAnalysis;

namespace Salix.Resource;

/// <summary>A source of raw binary blobs addressed by keys.</summary>
public interface IBlobSource<in TKey>
{
    /// <summary>Returns false only for a missing blob. The caller owns the opened stream. Other failures propagate.</summary>
    bool TryOpenRead(TKey key, [NotNullWhen(true)] out Stream? stream);

    /// <summary>Returns whether a blob exists for <paramref name="key"/>.</summary>
    bool Exists(TKey key)
    {
        bool found = TryOpenRead(key, out Stream? stream);
        stream?.Dispose();
        return found;
    }

    /// <summary>Opens a caller-owned stream or throws if the blob is missing.</summary>
    Stream OpenRead(TKey key) => TryOpenRead(key, out Stream? stream)
        ? stream : throw new FileNotFoundException(SR.BlobNotFound(key), key?.ToString());

    /// <summary>Reads the whole blob addressed by <paramref name="key"/> into a byte array.</summary>
    byte[] ReadAllBytes(TKey key)
    {
        using Stream stream = OpenRead(key);
        using MemoryStream bytes = new();
        stream.CopyTo(bytes);
        return bytes.ToArray();
    }
}
