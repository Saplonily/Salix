using System.Diagnostics.CodeAnalysis;

namespace Salix.IO;

/// <summary>Storage in an application-controlled directory on a local file system supporting atomic replacement.</summary>
/// <remarks>The root need not exist. Do not let untrusted processes modify the directory tree.</remarks>
public sealed partial class FileSystemStorage : IStorage
{
    private static readonly FileStreamOptions ReadOptions = new() { Share = FileShare.Read | FileShare.Delete };
    private static readonly FileStreamOptions AsyncReadOptions = new() { Share = FileShare.Read | FileShare.Delete, Options = FileOptions.Asynchronous };
    private readonly string _root;
    private readonly Lock _changes = new();

    public FileSystemStorage(string rootDirectory)
    {
        ArgumentException.ThrowIfNullOrEmpty(rootDirectory);
        _root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(rootDirectory));
    }

    private static FileAttributes? Attributes(string file)
    {
        try
        {
            return File.GetAttributes(file);
        }
        catch (Exception error) when (error is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
    }

    private string Resolve(string path, out FileAttributes? attributes)
    {
        Storage.ValidatePath(path);
        string current = _root;
        attributes = null;
        foreach (Range part in path.AsSpan().Split('/'))
        {
            current = Path.Combine(current, path[part]);
            attributes = Attributes(current);
            if (attributes is null)
            {
                return Path.Combine(_root, path.Replace('/', Path.DirectorySeparatorChar));
            }
            if ((attributes & FileAttributes.ReparsePoint) != 0)
            {
                throw new IOException(SR.StorageLink(path));
            }
        }
        return current;
    }

    private static bool IsFile(FileAttributes? attributes)
        => attributes.HasValue && (attributes.Value & FileAttributes.Directory) == 0;

    private Stream? TryOpenFile(string key, FileStreamOptions options)
    {
        string file = Resolve(key, out FileAttributes? attributes);
        if (!IsFile(attributes))
        {
            return null;
        }

        try
        {
            return File.Open(file, options);
        }
        catch (Exception error) when (error is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
    }

    /// <inheritdoc />
    public bool TryOpenRead(string key, [NotNullWhen(true)] out Stream? stream)
    {
        stream = TryOpenFile(key, ReadOptions);
        return stream is not null;
    }

    /// <inheritdoc />
    public ValueTask<Stream?> TryOpenReadAsync(string key, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return ValueTask.FromResult(TryOpenFile(key, AsyncReadOptions));
    }

    /// <inheritdoc />
    public bool Exists(string key)
    {
        Resolve(key, out FileAttributes? attributes);
        return IsFile(attributes);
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
        using Stream stream = this.OpenRead(key);
        byte[] data = new byte[checked((int)stream.Length)];
        stream.ReadExactly(data);
        return data;
    }

    /// <inheritdoc />
    public async ValueTask<byte[]> ReadAllBytesAsync(string key, CancellationToken cancellationToken = default)
    {
        Stream stream = await this.OpenReadAsync(key, cancellationToken).ConfigureAwait(false);
        await using (stream.ConfigureAwait(false))
        {
            byte[] data = new byte[checked((int)stream.Length)];
            await stream.ReadExactlyAsync(data, cancellationToken).ConfigureAwait(false);
            return data;
        }
    }

    /// <inheritdoc />
    public bool TryGetEntry(string path, out StorageEntry entry)
    {
        string file = Resolve(path, out FileAttributes? attributes);
        if (IsFile(attributes))
        {
            FileInfo info = new(file);
            entry = new StorageEntry(path, false, info.Length, info.LastWriteTimeUtc);
            return true;
        }

        if (attributes is not null && Children(new DirectoryInfo(file), path + "/").Any())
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
        if (directory == "")
        {
            return Attributes(_root) is null ? [] : Children(new DirectoryInfo(_root), "");
        }

        string folder = Resolve(directory, out FileAttributes? attributes);
        return (attributes & FileAttributes.Directory) == FileAttributes.Directory
            ? Children(new DirectoryInfo(folder), directory + "/") : [];
    }

    private static IEnumerable<StorageEntry> Children(DirectoryInfo folder, string prefix)
    {
        foreach (FileSystemInfo item in folder.EnumerateFileSystemInfos())
        {
            if (!Storage.IsValidName(item.Name) || (item.Attributes & FileAttributes.ReparsePoint) != 0)
            {
                continue;
            }

            string path = prefix + item.Name;
            if (item is FileInfo file)
            {
                yield return new StorageEntry(path, false, file.Length, file.LastWriteTimeUtc);
            }
            else if (item is DirectoryInfo subdirectory && Children(subdirectory, path + "/").Any())
            {
                yield return new StorageEntry(path, true);
            }
        }
    }

    /// <inheritdoc />
    public IAsyncEnumerable<StorageEntry> EnumerateAsync(string directory = "", CancellationToken cancellationToken = default)
        => Storage.EnumerateAsync(this, directory, cancellationToken);
}
