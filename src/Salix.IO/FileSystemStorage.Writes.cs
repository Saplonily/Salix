namespace Salix.IO;

public sealed partial class FileSystemStorage
{
    /// <inheritdoc />
    public void WriteAllBytes(string path, ReadOnlySpan<byte> data)
    {
        using PendingWrite pending = BeginWrite(path, FileOptions.None);
        using (pending.Stream)
        {
            pending.Stream.Write(data);
        }
        pending.Publish();
    }

    /// <inheritdoc />
    public ValueTask WriteAllBytesAsync(string path, ReadOnlyMemory<byte> data, CancellationToken cancellationToken = default)
        => WriteAsync(path, (stream, token) => stream.WriteAsync(data, token), cancellationToken);

    /// <inheritdoc />
    public void Write(string path, Action<Stream> write)
    {
        ArgumentNullException.ThrowIfNull(write);
        using PendingWrite pending = BeginWrite(path, FileOptions.None);
        using (pending.Stream)
        {
            write(pending.Stream);
        }
        pending.Publish();
    }

    /// <inheritdoc />
    public async ValueTask WriteAsync(string path, Func<Stream, CancellationToken, ValueTask> write, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(write);
        cancellationToken.ThrowIfCancellationRequested();
        using PendingWrite pending = BeginWrite(path, FileOptions.Asynchronous);
        await using (pending.Stream.ConfigureAwait(false))
        {
            await write(pending.Stream, cancellationToken).ConfigureAwait(false);
        }
        pending.Publish(cancellationToken);
    }

    private PendingWrite BeginWrite(string path, FileOptions options)
    {
        lock (_changes)
        {
            string target = Resolve(path, out FileAttributes? attributes);
            if ((attributes & FileAttributes.Directory) == FileAttributes.Directory)
            {
                throw new IOException(SR.StoragePathConflict(path));
            }
            string directory = Path.GetDirectoryName(target)!;
            Directory.CreateDirectory(directory);
            return new PendingWrite(this, directory, target, options);
        }
    }

    private sealed class PendingWrite : IDisposable
    {
        private readonly FileSystemStorage _owner;
        private readonly string _target;
        private bool _published;

        public FileStream Stream { get; }

        public PendingWrite(FileSystemStorage owner, string directory, string target, FileOptions options)
        {
            _owner = owner;
            _target = target;
            // Keep the temporary file on the destination volume so publication is a single rename.
            string temporary = Path.Combine(directory, Storage.TemporaryPrefix + Guid.NewGuid().ToString("N"));
            Stream = File.Open(temporary, new FileStreamOptions
            {
                Mode = FileMode.CreateNew,
                Access = FileAccess.Write,
                Share = FileShare.None,
                Options = options,
            });
        }

        public void Publish(CancellationToken cancellationToken = default)
        {
            lock (_owner._changes)
            {
                cancellationToken.ThrowIfCancellationRequested();
                // On Windows MoveFileEx cannot overwrite an open destination even with delete sharing.
                if (OperatingSystem.IsWindows() && Attributes(_target) is not null)
                {
                    File.Replace(Stream.Name, _target, null);
                }
                else
                {
                    File.Move(Stream.Name, _target, overwrite: true);
                }
                _published = true;
            }
        }

        public void Dispose()
        {
            if (!_published)
            {
                lock (_owner._changes)
                {
                    _owner.DeleteFile(Stream.Name);
                }
            }
        }
    }

    /// <inheritdoc />
    public bool Delete(string path)
    {
        lock (_changes)
        {
            string target = Resolve(path, out FileAttributes? attributes);
            if (!IsFile(attributes))
            {
                return false;
            }
            DeleteFile(target);
            return true;
        }
    }

    /// <inheritdoc />
    public ValueTask<bool> DeleteAsync(string path, CancellationToken cancellationToken = default)
        => Storage.DeleteAsync(this, path, cancellationToken);

    private void DeleteFile(string file)
    {
        File.Delete(file);
        string directory = Path.GetDirectoryName(file)!;
        while (directory != _root)
        {
            try
            {
                if (Directory.EnumerateFileSystemEntries(directory).Any())
                {
                    break;
                }
                Directory.Delete(directory);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                // Empty directories are invisible; pruning must not turn a completed deletion into a failure.
                break;
            }
            directory = Path.GetDirectoryName(directory)!;
        }
    }
}
