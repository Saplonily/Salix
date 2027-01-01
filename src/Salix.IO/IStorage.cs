namespace Salix.IO;

/// <summary>Hierarchical storage that also supports synchronous operations.</summary>
public interface IStorage : IAsyncStorage, IBlobSource<string>
{
    /// <summary>Publishes the complete contents or leaves the previous file intact.</summary>
    void WriteAllBytes(string path, ReadOnlySpan<byte> data);

    /// <summary>Publishes after the synchronous writer returns and the borrowed stream closes successfully.</summary>
    /// <remarks>Never pass an async lambda. Use <see cref="IAsyncStorage.WriteAsync"/> for asynchronous writers.</remarks>
    void Write(string path, Action<Stream> write);

    /// <summary>Deletes one file, returning false if there is no file at the path.</summary>
    bool Delete(string path);

    /// <summary>Enumerates direct children in no particular order. An empty directory path denotes the root.</summary>
    IEnumerable<StorageEntry> Enumerate(string directory = "");

    /// <summary>Gets the file or directory entry, returning false if it is missing.</summary>
    bool TryGetEntry(string path, out StorageEntry entry);
}
