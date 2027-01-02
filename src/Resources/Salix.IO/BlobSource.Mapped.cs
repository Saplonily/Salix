using System.Diagnostics.CodeAnalysis;

namespace Salix.IO;

public static partial class BlobSource
{
    private class AsyncMappedSource<TKey, TSourceKey, TSource> : IAsyncBlobSource<TKey>
        where TSource : IAsyncBlobSource<TSourceKey>
    {
        private readonly Func<TKey, TSourceKey> _map;
        protected TSource Source { get; }

        public AsyncMappedSource(TSource source, Func<TKey, TSourceKey> map)
        {
            ArgumentNullException.ThrowIfNull(source);
            ArgumentNullException.ThrowIfNull(map);
            Source = source;
            _map = map;
        }

        protected TSourceKey Map(TKey key, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return _map(key);
        }

        public ValueTask<Stream?> TryOpenReadAsync(TKey key, CancellationToken cancellationToken = default)
            => Source.TryOpenReadAsync(Map(key, cancellationToken), cancellationToken);

        public ValueTask<bool> ExistsAsync(TKey key, CancellationToken cancellationToken = default)
            => Source.ExistsAsync(Map(key, cancellationToken), cancellationToken);

        public ValueTask<byte[]> ReadAllBytesAsync(TKey key, CancellationToken cancellationToken = default)
            => Source.ReadAllBytesAsync(Map(key, cancellationToken), cancellationToken);
    }

    private sealed class MappedSource<TKey, TSourceKey> : AsyncMappedSource<TKey, TSourceKey, IBlobSource<TSourceKey>>, IBlobSource<TKey>
    {
        public MappedSource(IBlobSource<TSourceKey> source, Func<TKey, TSourceKey> map) : base(source, map) { }

        public bool TryOpenRead(TKey key, [NotNullWhen(true)] out Stream? stream)
            => Source.TryOpenRead(Map(key), out stream);

        public bool Exists(TKey key) => Source.Exists(Map(key));
        public byte[] ReadAllBytes(TKey key) => Source.ReadAllBytes(Map(key));
    }
}
