namespace Salix.IO;

public static partial class BlobSource
{
    /// <summary>Opens a caller-owned stream or throws <see cref="BlobNotFoundException"/> if the blob is missing.</summary>
    public static async ValueTask<Stream> OpenReadAsync<TKey>(this IAsyncBlobSource<TKey> source, TKey key, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        return await source.TryOpenReadAsync(key, cancellationToken).ConfigureAwait(false) ?? throw new BlobNotFoundException(key);
    }

    /// <summary>Implements an asynchronous open by calling the synchronous source on the current thread.</summary>
    public static ValueTask<Stream?> TryOpenReadAsValueTask<TKey>(IBlobSource<TKey> source, TKey key, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        cancellationToken.ThrowIfCancellationRequested();
        source.TryOpenRead(key, out Stream? stream);
        return ValueTask.FromResult(stream);
    }

    /// <summary>Implements an existence check by asynchronously opening and disposing the stream.</summary>
    public static async ValueTask<bool> ExistsViaOpenAsync<TKey>(IAsyncBlobSource<TKey> source, TKey key, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        Stream? stream = await source.TryOpenReadAsync(key, cancellationToken).ConfigureAwait(false);
        if (stream is null)
        {
            return false;
        }

        await stream.DisposeAsync().ConfigureAwait(false);
        return true;
    }

    /// <summary>Implements a whole-blob read by asynchronously copying and disposing the opened stream.</summary>
    public static async ValueTask<byte[]> ReadAllBytesViaStreamAsync<TKey>(IAsyncBlobSource<TKey> source, TKey key, CancellationToken cancellationToken = default)
    {
        Stream stream = await source.OpenReadAsync(key, cancellationToken).ConfigureAwait(false);
        await using (stream.ConfigureAwait(false))
        {
            using MemoryStream bytes = new();
            await stream.CopyToAsync(bytes, cancellationToken).ConfigureAwait(false);
            return bytes.ToArray();
        }
    }
}
