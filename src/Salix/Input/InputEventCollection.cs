using System.Numerics;

namespace Salix;

/// <summary>An ordered view of the current input window's events. Direct foreach iteration does not allocate.</summary>
public readonly struct InputEventCollection
{
    private readonly IReadOnlyList<InputEvent>? _events;
    private readonly Matrix3x2 _transform;

    internal InputEventCollection(IReadOnlyList<InputEvent>? events, Matrix3x2 transform)
    {
        _events = events;
        _transform = transform;
    }

    public int Count => _events?.Count ?? 0;

    public InputEvent this[int index] => (_events ?? Array.Empty<InputEvent>())[index].Transformed(_transform);

    public Enumerator GetEnumerator() => new(this);

    public struct Enumerator
    {
        private readonly InputEventCollection _events;
        private int _index;

        internal Enumerator(InputEventCollection events)
        {
            _events = events;
            _index = -1;
        }

        public readonly InputEvent Current => _events[_index];

        public bool MoveNext() => ++_index < _events.Count;
    }
}
