using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;

namespace Salix.IO;

/// <summary>Volatile storage with ordinal, case-sensitive paths and independent read streams.</summary>
public sealed class MemoryStorage : IStorage
{
    private readonly ConcurrentDictionary<string, (byte[] Data, DateTimeOffset Modified)> _files = new(StringComparer.Ordinal);
    private readonly Lock _publishLock = new();

    /// <inheritdoc />
    public bool TryOpenRead(string key, [NotNullWhen(true)] out Stream? stream)
    {
        Storage.ValidatePath(key);
        stream = _files.TryGetValue(key, out var file) ? new MemoryStream(file.Data, writable: false) : null;
        return stream is not null;
    }

    /// <inheritdoc />
    public ValueTask<Stream?> TryOpenReadAsync(string key, CancellationToken cancellationToken = default)
        => BlobSource.TryOpenReadAsValueTask(this, key, cancellationToken);

    /// <inheritdoc />
    public bool Exists(string key)
    {
        Storage.ValidatePath(key);
        return _files.ContainsKey(key);
    }

    /// <inheritdoc />
    public ValueTask<bool> ExistsAsync(string key, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return ValueTask.FromResult(Exists(key));
    }

    /// <inheritdoc />
    public byte[] ReadAllBytes(string key)
    {
        Storage.ValidatePath(key);
        return _files.TryGetValue(key, out var file) ? file.Data.ToArray() : throw new BlobNotFoundException(key);
    }

    /// <inheritdoc />
    public ValueTask<byte[]> ReadAllBytesAsync(string key, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return ValueTask.FromResult(ReadAllBytes(key));
    }

    /// <inheritdoc />
    public void WriteAllBytes(string path, ReadOnlySpan<byte> data)
    {
        Storage.ValidatePath(path);
        Publish(path, data.ToArray());
    }

    /// <inheritdoc />
    public ValueTask WriteAllBytesAsync(string path, ReadOnlyMemory<byte> data, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Storage.ValidatePath(path);
        Publish(path, data.ToArray(), cancellationToken);
        return ValueTask.CompletedTask;
    }

    /// <inheritdoc />
    public void Write(string path, Action<Stream> write)
    {
        ArgumentNullException.ThrowIfNull(write);
        Storage.ValidatePath(path);
        using MemoryStream pending = new();
        write(pending);
        Publish(path, pending.ToArray());
    }

    /// <inheritdoc />
    public async ValueTask WriteAsync(string path, Func<Stream, CancellationToken, ValueTask> write, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(write);
        cancellationToken.ThrowIfCancellationRequested();
        Storage.ValidatePath(path);
        using MemoryStream pending = new();
        await write(pending, cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        Publish(path, pending.ToArray(), cancellationToken);
    }

    private void Publish(string path, byte[] data, CancellationToken cancellationToken = default)
    {
        lock (_publishLock)
        {
            for (int i = path.IndexOf('/'); i >= 0; i = path.IndexOf('/', i + 1))
            {
                if (_files.ContainsKey(path[..i]))
                {
                    throw new IOException(SR.StoragePathConflict(path));
                }
            }

            if (!_files.ContainsKey(path) && HasChildren(path))
            {
                throw new IOException(SR.StoragePathConflict(path));
            }

            cancellationToken.ThrowIfCancellationRequested();
            _files[path] = (data, DateTimeOffset.UtcNow);
        }
    }

    /// <inheritdoc />
    public bool Delete(string path)
    {
        Storage.ValidatePath(path);
        return _files.TryRemove(path, out _);
    }

    /// <inheritdoc />
    public ValueTask<bool> DeleteAsync(string path, CancellationToken cancellationToken = default)
        => Storage.DeleteAsync(this, path, cancellationToken);

    private bool HasChildren(string path)
    {
        string prefix = path + "/";
        return _files.Any(pair => pair.Key.StartsWith(prefix, StringComparison.Ordinal));
    }

    /// <inheritdoc />
    public bool TryGetEntry(string path, out StorageEntry entry)
    {
        Storage.ValidatePath(path);
        if (_files.TryGetValue(path, out var file))
        {
            entry = new StorageEntry(path, false, file.Data.LongLength, file.Modified);
            return true;
        }

        if (HasChildren(path))
        {
            entry = new StorageEntry(path, true);
            return true;
        }

        entry = default;
        return false;
    }

    /// <inheritdoc />
    public ValueTask<StorageEntry?> TryGetEntryAsync(string path, CancellationToken cancellationToken = default)
        => Storage.TryGetEntryAsync(this, path, cancellationToken);

    /// <inheritdoc />
    public IEnumerable<StorageEntry> Enumerate(string directory = "")
    {
        string prefix = "";
        if (directory != "")
        {
            Storage.ValidatePath(directory);
            prefix = directory + "/";
        }

        HashSet<string> directories = new(StringComparer.Ordinal);
        foreach (var (path, file) in _files)
        {
            if (!path.StartsWith(prefix, StringComparison.Ordinal))
            {
                continue;
            }

            int end = path.IndexOf('/', prefix.Length);
            if (end < 0)
            {
                yield return new StorageEntry(path, false, file.Data.LongLength, file.Modified);
            }
            else if (directories.Add(path[..end]))
            {
                yield return new StorageEntry(path[..end], true);
            }
        }
    }

    /// <inheritdoc />
    public IAsyncEnumerable<StorageEntry> EnumerateAsync(string directory = "", CancellationToken cancellationToken = default)
        => Storage.EnumerateAsync(this, directory, cancellationToken);
}
