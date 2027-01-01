namespace Salix;

/// <summary>Pointer samples in delivery order, excluding wheel and relative mouse motion.</summary>
public readonly struct PointerEventCollection
{
    private readonly InputEventCollection _events;
    private readonly List<int>? _indices;

    internal PointerEventCollection(InputEventCollection events, List<int>? indices)
    {
        _events = events;
        _indices = indices;
    }

    public int Count => _indices?.Count ?? 0;

    public PointerEvent this[int index]
    {
        get
        {
            if (_indices is null) throw new ArgumentOutOfRangeException(nameof(index));
            int source = _indices[index];
            return new PointerEvent(_events[source], source);
        }
    }

    public Enumerator GetEnumerator() => new(this);

    public struct Enumerator
    {
        private readonly PointerEventCollection _events;
        private int _index;

        internal Enumerator(PointerEventCollection events)
        {
            _events = events;
            _index = -1;
        }

        public readonly PointerEvent Current => _events[_index];
        public bool MoveNext() => ++_index < _events.Count;
    }
}
