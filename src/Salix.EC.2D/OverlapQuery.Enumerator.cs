using System.Numerics;
using Salix.Collision;

namespace Salix.EC;

public readonly ref partial struct OverlapQuery<T, TState> where T : Collider2D
{
    public ref struct Enumerator
    {
        private readonly OverlapQuery<T, TState> _query;
        private readonly Box2 _bounds;
        private int _next;

        internal Enumerator(OverlapQuery<T, TState> query)
        {
            _query = query;
            _bounds = query._shapes.IsEmpty
                ? query._single.Translated(query._position).Bounds
                : Shape2.GetBounds(query._shapes, query._position);
            Current = null!;
        }

        public T Current { get; private set; }

        public bool MoveNext()
        {
            if (_query._shapes.IsEmpty && _query._single.IsEmpty)
            {
                return false;
            }

            var candidates = _query._candidates;
            ReadOnlySpan<Shape2> shapes = _query._shapes.IsEmpty
                ? new ReadOnlySpan<Shape2>(in _query._single)
                : _query._shapes;
            while (_next < candidates.Items.Count)
            {
                T item = candidates.Items[_next++];
                if (!candidates.Includes(item) || item.Shapes.IsEmpty)
                {
                    continue;
                }

                Vector2 position = item.Position;
                if (shapes.Length > 1 || item.Shapes.Length > 1)
                {
                    Box2 bounds = item.GetBoundsAt(position);
                    if (_bounds.Right < bounds.Left || _bounds.Left > bounds.Right ||
                        _bounds.Bottom < bounds.Top || _bounds.Top > bounds.Bottom)
                    {
                        continue;
                    }
                }

                if (Collision2D.Overlaps(shapes, _query._position, item.Shapes, position))
                {
                    Current = item;
                    return true;
                }
            }

            return false;
        }
    }
}
