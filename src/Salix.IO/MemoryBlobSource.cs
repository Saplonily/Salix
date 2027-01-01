using System.Diagnostics.CodeAnalysis;

namespace Salix.IO;

/// <summary>
/// A <see cref="IBlobSource{TKey}"/> backed by an in-memory dictionary of keys to bytes. Useful for embedded assets and
/// for unit tests that must not touch the file system.
/// </summary>
/// <typeparam name="TKey">Key type that addresses a blob.</typeparam>
public sealed class MemoryBlobSource<TKey> : IBlobSource<TKey>
    where TKey : notnull
{
    private readonly Dictionary<TKey, ReadOnlyMemory<byte>> _blobs;

    /// <summary>Creates an empty source.</summary>
    public MemoryBlobSource() => _blobs = [];

    /// <summary>Creates a source from existing blobs.</summary>
    public MemoryBlobSource(IReadOnlyDictionary<TKey, ReadOnlyMemory<byte>> blobs, IEqualityComparer<TKey>? keyComparer = null)
    {
        ArgumentNullException.ThrowIfNull(blobs);
        _blobs = new Dictionary<TKey, ReadOnlyMemory<byte>>(blobs.Count, keyComparer ?? EqualityComparer<TKey>.Default);

        foreach (KeyValuePair<TKey, ReadOnlyMemory<byte>> pair in blobs)
        {
            _blobs.Add(pair.Key, pair.Value);
        }
    }

    /// <summary>Registers or replaces the blob for <paramref name="key"/>.</summary>
    public void Add(TKey key, ReadOnlyMemory<byte> data)
    {
        ArgumentNullException.ThrowIfNull(key);
        _blobs[key] = data;
    }

    /// <inheritdoc />
    public bool TryOpenRead(TKey key, [NotNullWhen(true)] out Stream? stream)
    {
        stream = _blobs.TryGetValue(key, out ReadOnlyMemory<byte> data)
            ? new MemoryStream(data.ToArray(), writable: false) : null;
        return stream is not null;
    }

    /// <inheritdoc />
    public ValueTask<Stream?> TryOpenReadAsync(TKey key, CancellationToken cancellationToken = default)
        => BlobSource.TryOpenReadAsValueTask(this, key, cancellationToken);

    /// <inheritdoc />
    public bool Exists(TKey key) => _blobs.ContainsKey(key);

    /// <inheritdoc />
    public ValueTask<bool> ExistsAsync(TKey key, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return ValueTask.FromResult(Exists(key));
    }

    /// <inheritdoc />
    public byte[] ReadAllBytes(TKey key) => Get(key).ToArray();

    /// <inheritdoc />
    public ValueTask<byte[]> ReadAllBytesAsync(TKey key, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return ValueTask.FromResult(ReadAllBytes(key));
    }

    private ReadOnlyMemory<byte> Get(TKey key)
    {
        ArgumentNullException.ThrowIfNull(key);

        return _blobs.TryGetValue(key, out ReadOnlyMemory<byte> data)
            ? data
            : throw new BlobNotFoundException(key);
    }
}
