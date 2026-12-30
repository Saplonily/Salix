using System.Diagnostics.CodeAnalysis;

namespace Salix.Resource;

public static partial class BlobSource
{
    private sealed class MappedSource<TKey, TSourceKey> : IBlobSource<TKey>
    {
        private readonly IBlobSource<TSourceKey> _source;
        private readonly Func<TKey, TSourceKey> _map;

        public MappedSource(IBlobSource<TSourceKey> source, Func<TKey, TSourceKey> map)
        {
            _source = source;
            _map = map;
        }

        public bool TryOpenRead(TKey key, [NotNullWhen(true)] out Stream? stream)
            => _source.TryOpenRead(_map(key), out stream);

        public bool Exists(TKey key) => _source.Exists(_map(key));
        public Stream OpenRead(TKey key) => _source.OpenRead(_map(key));
        public byte[] ReadAllBytes(TKey key) => _source.ReadAllBytes(_map(key));
    }
}
