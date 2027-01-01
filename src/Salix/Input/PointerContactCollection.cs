using System.Numerics;

namespace Salix;

/// <summary>Contacts active or ended in this input window, in press order.</summary>
public readonly struct PointerContactCollection
{
    private readonly Input? _input;
    private readonly Matrix3x2 _transform;

    internal PointerContactCollection(Input? input, Matrix3x2 transform)
    {
        _input = input;
        _transform = transform;
    }

    private PointerContactView All => new(_input, _transform, null);

    /// <summary>Presses that began in this window, in the order of their down events.</summary>
    public PointerContactView Started => new(_input, _transform, null, startedOnly: true);

    /// <summary>Contacts still held, in press order.</summary>
    public PointerContactView Active => new(_input, _transform, _input?.ContactBuffer.Active);

    /// <summary>Released or canceled contacts, in termination order.</summary>
    public PointerContactView Ended => new(_input, _transform, _input?.ContactBuffer.Ended);

    public int Count => All.Count;
    public PointerContact this[int index] => All[index];
    public PointerContactView.Enumerator GetEnumerator() => All.GetEnumerator();

    /// <summary>Finds a press through the window in which it ends. A reset drops it immediately.</summary>
    public bool TryGet(PointerContactId id, out PointerContact contact)
    {
        if (_input is not null)
        {
            foreach (PointerContact candidate in _input.ContactBuffer.Contacts)
            {
                if (candidate.Id != id) continue;
                contact = candidate.InView(_transform, _input.TimestampSeconds);
                return true;
            }
        }
        contact = default;
        return false;
    }
}

/// <summary>A live, indexed view of contacts in the input context's coordinate space.</summary>
public readonly struct PointerContactView
{
    private readonly Input? _input;
    private readonly Matrix3x2 _transform;
    private readonly List<int>? _indices;
    private readonly bool _startedOnly;

    internal PointerContactView(Input? input, Matrix3x2 transform, List<int>? indices, bool startedOnly = false)
    {
        _input = input;
        _transform = transform;
        _indices = indices;
        _startedOnly = startedOnly;
    }

    private int Offset => _startedOnly ? _input?.ContactBuffer.FirstStarted ?? 0 : 0;
    public int Count => _indices?.Count ?? (_input?.ContactBuffer.Contacts.Count ?? 0) - Offset;

    public PointerContact this[int index]
    {
        get
        {
            if (_input is null || index < 0) throw new ArgumentOutOfRangeException(nameof(index));
            PointerContact contact = _input.ContactBuffer.Contacts[_indices is null ? Offset + index : _indices[index]];
            return contact.InView(_transform, _input.TimestampSeconds);
        }
    }

    public Enumerator GetEnumerator() => new(this);

    public struct Enumerator
    {
        private readonly PointerContactView _view;
        private int _index;

        internal Enumerator(PointerContactView view)
        {
            _view = view;
            _index = -1;
        }

        public readonly PointerContact Current => _view[_index];
        public bool MoveNext() => ++_index < _view.Count;
    }
}
