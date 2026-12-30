using System.Diagnostics.CodeAnalysis;

namespace Salix.Resource;

public static partial class BlobSource
{
    private sealed class OverlaySource<TKey> : IBlobSource<TKey>
    {
        private readonly IBlobSource<TKey>[] _sources;

        public OverlaySource(IBlobSource<TKey>[] sources) => _sources = sources;

        public bool TryOpenRead(TKey key, [NotNullWhen(true)] out Stream? stream)
        {
            foreach (var source in _sources)
            {
                if (source.TryOpenRead(key, out stream))
                {
                    return true;
                }
            }

            stream = null;
            return false;
        }
    }
}
