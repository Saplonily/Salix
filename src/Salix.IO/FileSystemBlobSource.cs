using System.Diagnostics.CodeAnalysis;

namespace Salix.IO;

/// <summary>
/// A <see cref="IBlobSource{TKey}"/> over a directory on the local file system. Keys are relative paths under the root
/// directory; every resolved path is checked to stay inside the root so a key such as <c>../secret</c> cannot escape it.
/// </summary>
public sealed class FileSystemBlobSource : IBlobSource<string>
{
    private static readonly FileStreamOptions AsyncReadOptions = new() { Options = FileOptions.Asynchronous };

    private readonly string _root;
    private readonly string _rootWithSeparator;

    /// <summary>Creates a source rooted at <paramref name="rootDirectory"/>; the directory itself need not exist yet.</summary>
    public FileSystemBlobSource(string rootDirectory)
    {
        ArgumentException.ThrowIfNullOrEmpty(rootDirectory);

        _root = Path.GetFullPath(rootDirectory);
        _rootWithSeparator = Path.EndsInDirectorySeparator(_root) ? _root : _root + Path.DirectorySeparatorChar;
    }

    /// <summary>Absolute root directory that keys resolve against.</summary>
    public string RootDirectory => _root;

    /// <inheritdoc />
    public bool TryOpenRead(string key, [NotNullWhen(true)] out Stream? stream)
    {
        stream = TryOpenFile(key, useAsync: false);
        return stream is not null;
    }

    /// <inheritdoc />
    public ValueTask<Stream?> TryOpenReadAsync(string key, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return ValueTask.FromResult(TryOpenFile(key, useAsync: true));
    }

    private Stream? TryOpenFile(string key, bool useAsync)
    {
        string path = Resolve(key);
        try
        {
            return useAsync ? File.Open(path, AsyncReadOptions) : File.OpenRead(path);
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
    }

    /// <inheritdoc />
    public bool Exists(string key) => BlobSource.ExistsViaOpen(this, key);

    /// <inheritdoc />
    public ValueTask<bool> ExistsAsync(string key, CancellationToken cancellationToken = default)
        => BlobSource.ExistsViaOpenAsync(this, key, cancellationToken);

    /// <inheritdoc />
    public byte[] ReadAllBytes(string key)
    {
        string path = Resolve(key);
        try
        {
            return File.ReadAllBytes(path);
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            throw new BlobNotFoundException(key);
        }
    }

    /// <inheritdoc />
    public async ValueTask<byte[]> ReadAllBytesAsync(string key, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        string path = Resolve(key);
        try
        {
            return await File.ReadAllBytesAsync(path, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            throw new BlobNotFoundException(key);
        }
    }

    private string Resolve(string key)
    {
        ArgumentException.ThrowIfNullOrEmpty(key);

        string combined = Path.GetFullPath(Path.Combine(_root, key));

        // Compare against the separator-terminated root so a sibling like "<root>-backup" is not mistaken for a child.
        if (!combined.Equals(_root, StringComparison.OrdinalIgnoreCase) &&
            !combined.StartsWith(_rootWithSeparator, StringComparison.OrdinalIgnoreCase))
        {
            throw new IOException(SR.BlobEscapesRoot(combined));
        }

        return combined;
    }
}
