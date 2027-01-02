namespace Salix.IO;

/// <summary>A source of raw binary blobs that can be opened asynchronously by key.</summary>
/// <remarks>Operations may complete synchronously and do not imply a thread switch.</remarks>
public interface IAsyncBlobSource<in TKey>
{
    /// <summary>Returns a caller-owned stream, or null only for a missing blob. Cancellation and other failures propagate.</summary>
    ValueTask<Stream?> TryOpenReadAsync(TKey key, CancellationToken cancellationToken = default);

    /// <summary>Returns false only for a missing blob. A successful check does not guarantee a subsequent open will succeed.</summary>
    ValueTask<bool> ExistsAsync(TKey key, CancellationToken cancellationToken = default);

    /// <summary>Reads the whole blob into a byte array or throws <see cref="BlobNotFoundException"/> if it is missing.</summary>
    ValueTask<byte[]> ReadAllBytesAsync(TKey key, CancellationToken cancellationToken = default);
}
