using System.Diagnostics.CodeAnalysis;

namespace Salix.IO;

public static partial class BlobSource
{
    private class AsyncOverlaySource<TKey, TSource> : IAsyncBlobSource<TKey>
        where TSource : IAsyncBlobSource<TKey>
    {
        protected TSource[] Sources { get; }

        public AsyncOverlaySource(TSource[] sources)
        {
            ArgumentNullException.ThrowIfNull(sources);
            foreach (var source in sources)
            {
                ArgumentNullException.ThrowIfNull(source);
            }
            Sources = [.. sources];
        }

        public async ValueTask<Stream?> TryOpenReadAsync(TKey key, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            foreach (var source in Sources)
            {
                Stream? stream = await source.TryOpenReadAsync(key, cancellationToken).ConfigureAwait(false);
                if (stream is not null)
                {
                    return stream;
                }
            }

            return null;
        }

        public ValueTask<byte[]> ReadAllBytesAsync(TKey key, CancellationToken cancellationToken = default)
            => ReadAllBytesViaStreamAsync(this, key, cancellationToken);

        public async ValueTask<bool> ExistsAsync(TKey key, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            foreach (var source in Sources)
            {
                if (await source.ExistsAsync(key, cancellationToken).ConfigureAwait(false))
                {
                    return true;
                }
            }

            return false;
        }
    }

    private sealed class OverlaySource<TKey> : AsyncOverlaySource<TKey, IBlobSource<TKey>>, IBlobSource<TKey>
    {
        public OverlaySource(IBlobSource<TKey>[] sources) : base(sources) { }

        public bool TryOpenRead(TKey key, [NotNullWhen(true)] out Stream? stream)
        {
            foreach (var source in Sources)
            {
                if (source.TryOpenRead(key, out stream))
                {
                    return true;
                }
            }

            stream = null;
            return false;
        }

        public byte[] ReadAllBytes(TKey key) => ReadAllBytesViaStream(this, key);

        public bool Exists(TKey key)
        {
            foreach (var source in Sources)
            {
                if (source.Exists(key))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
