using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

namespace Salix.IO;

public static partial class Storage
{
    /// <summary>Creates a borrowed view rooted at a relative directory without creating the directory.</summary>
    public static IStorage Substorage(this IStorage storage, string directory) => new StorageView(storage, directory);

    /// <summary>Creates a borrowed asynchronous view rooted at a relative directory without creating the directory.</summary>
    public static IAsyncStorage Substorage(this IAsyncStorage storage, string directory)
        => new AsyncStorageView<IAsyncStorage>(storage, directory);

    private class AsyncStorageView<TStorage> : IAsyncStorage where TStorage : IAsyncStorage
    {
        private readonly string _directory;
        protected TStorage Parent { get; }

        public AsyncStorageView(TStorage storage, string directory)
        {
            ArgumentNullException.ThrowIfNull(storage);
            ValidatePath(directory);
            Parent = storage;
            _directory = directory;
        }

        protected string Resolve(string path)
        {
            ValidatePath(path);
            return _directory + "/" + path;
        }

        protected string ResolveDirectory(string directory) => directory == "" ? _directory : Resolve(directory);

        protected StorageEntry Relative(StorageEntry entry)
            => new(entry.Path[(_directory.Length + 1)..], entry.IsDirectory, entry.Size, entry.LastModified);

        public ValueTask<Stream?> TryOpenReadAsync(string key, CancellationToken cancellationToken = default)
            => Parent.TryOpenReadAsync(Resolve(key), cancellationToken);

        public ValueTask<bool> ExistsAsync(string key, CancellationToken cancellationToken = default)
            => Parent.ExistsAsync(Resolve(key), cancellationToken);

        public async ValueTask<byte[]> ReadAllBytesAsync(string key, CancellationToken cancellationToken = default)
        {
            try
            {
                return await Parent.ReadAllBytesAsync(Resolve(key), cancellationToken).ConfigureAwait(false);
            }
            catch (BlobNotFoundException)
            {
                throw new BlobNotFoundException(key);
            }
        }

        public ValueTask WriteAllBytesAsync(string path, ReadOnlyMemory<byte> data, CancellationToken cancellationToken = default)
            => Parent.WriteAllBytesAsync(Resolve(path), data, cancellationToken);

        public ValueTask WriteAsync(string path, Func<Stream, CancellationToken, ValueTask> write, CancellationToken cancellationToken = default)
            => Parent.WriteAsync(Resolve(path), write, cancellationToken);

        public ValueTask<bool> DeleteAsync(string path, CancellationToken cancellationToken = default)
            => Parent.DeleteAsync(Resolve(path), cancellationToken);

        public async IAsyncEnumerable<StorageEntry> EnumerateAsync(string directory = "",
            [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            await foreach (StorageEntry entry in Parent.EnumerateAsync(ResolveDirectory(directory), cancellationToken).ConfigureAwait(false))
            {
                yield return Relative(entry);
            }
        }

        public async ValueTask<StorageEntry?> TryGetEntryAsync(string path, CancellationToken cancellationToken = default)
        {
            StorageEntry? entry = await Parent.TryGetEntryAsync(Resolve(path), cancellationToken).ConfigureAwait(false);
            return entry.HasValue ? Relative(entry.Value) : null;
        }
    }

    private sealed class StorageView : AsyncStorageView<IStorage>, IStorage
    {
        public StorageView(IStorage storage, string directory) : base(storage, directory) { }

        public bool TryOpenRead(string key, [NotNullWhen(true)] out Stream? stream)
            => Parent.TryOpenRead(Resolve(key), out stream);

        public bool Exists(string key) => Parent.Exists(Resolve(key));

        public byte[] ReadAllBytes(string key)
        {
            try
            {
                return Parent.ReadAllBytes(Resolve(key));
            }
            catch (BlobNotFoundException)
            {
                throw new BlobNotFoundException(key);
            }
        }

        public void WriteAllBytes(string path, ReadOnlySpan<byte> data) => Parent.WriteAllBytes(Resolve(path), data);
        public void Write(string path, Action<Stream> write) => Parent.Write(Resolve(path), write);
        public bool Delete(string path) => Parent.Delete(Resolve(path));

        public IEnumerable<StorageEntry> Enumerate(string directory = "")
        {
            foreach (StorageEntry entry in Parent.Enumerate(ResolveDirectory(directory)))
            {
                yield return Relative(entry);
            }
        }

        public bool TryGetEntry(string path, out StorageEntry entry)
        {
            if (!Parent.TryGetEntry(Resolve(path), out entry))
            {
                return false;
            }

            entry = Relative(entry);
            return true;
        }
    }
}
