namespace Salix.IO;

/// <summary>Hierarchical storage with asynchronous reads and atomic single-file replacement.</summary>
/// <remarks>Paths are relative and slash-separated. Directories are implicit. Blob operations address files only.</remarks>
public interface IAsyncStorage : IAsyncBlobSource<string>
{
    /// <summary>Publishes the complete contents or leaves the previous file intact. Keep the buffer stable until completion.</summary>
    ValueTask WriteAllBytesAsync(string path, ReadOnlyMemory<byte> data, CancellationToken cancellationToken = default);

    /// <summary>Publishes only after the writer and stream finish successfully. The writer borrows the stream until it completes.</summary>
    ValueTask WriteAsync(string path, Func<Stream, CancellationToken, ValueTask> write, CancellationToken cancellationToken = default);

    /// <summary>Deletes one file, returning false if there is no file at the path.</summary>
    ValueTask<bool> DeleteAsync(string path, CancellationToken cancellationToken = default);

    /// <summary>Enumerates direct children in no particular order. An empty directory path denotes the root.</summary>
    IAsyncEnumerable<StorageEntry> EnumerateAsync(string directory = "", CancellationToken cancellationToken = default);

    /// <summary>Returns the file or directory entry, or null if it is missing.</summary>
    ValueTask<StorageEntry?> TryGetEntryAsync(string path, CancellationToken cancellationToken = default);
}
