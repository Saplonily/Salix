namespace Salix.IO;

/// <summary>Metadata observed for one file or implicit directory.</summary>
public readonly struct StorageEntry
{
    public StorageEntry(string path, bool isDirectory, long? size = null, DateTimeOffset? lastModified = null)
    {
        Path = path;
        IsDirectory = isDirectory;
        Size = size;
        LastModified = lastModified;
    }

    /// <summary>Slash-separated path relative to the storage root, not the directory being enumerated.</summary>
    public string Path { get; }
    public bool IsDirectory { get; }

    /// <summary>File length in bytes, if known.</summary>
    public long? Size { get; }

    /// <summary>Last modification time, if known.</summary>
    public DateTimeOffset? LastModified { get; }
}
