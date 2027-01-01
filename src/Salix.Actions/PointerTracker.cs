namespace Salix.Actions;

/// <summary>Routes presses to exclusive slots. Use one tracker per input stream and group of competing targets.</summary>
public sealed class PointerTracker<TSlot> where TSlot : notnull
{
    private readonly List<Binding> _bindings = [];
    private readonly IEqualityComparer<TSlot> _comparer;
    private InputContext _input;
    private long _window;
    private long _version;
    private bool _processing;
    private bool _captured;

    private readonly struct Binding
    {
        public TSlot Slot { get; }
        public PointerContactId Id { get; }
        public PointerId Pointer { get; }
        public MouseButton? Button { get; }
        public int Index { get; init; }

        public Binding(TSlot slot, PointerPress<TSlot> press, int index)
        {
            Slot = slot;
            Id = press.ContactId;
            Pointer = press.Pointer;
            Button = press.Button;
            Index = index;
        }
    }

    public PointerTracker(IEqualityComparer<TSlot>? comparer = null)
    {
        _comparer = comparer ?? EqualityComparer<TSlot>.Default;
    }

    public int Count { get; private set; }

    /// <summary>Enumerate once per window, even when stationary. Only enumerating advances ownership.</summary>
    public Changes Process(InputContext input) => new(this, input);

    public bool IsOccupied(TSlot slot) => Find(slot) >= 0;

    /// <summary>Reads final contact state in the coordinates of the last processed window.</summary>
    public bool TryGetActive(TSlot slot, out PointerContact contact)
    {
        RequireIdle();
        int index = Find(slot);
        if (index >= 0 && _window == _input.WindowIndex)
        {
            contact = _input.PointerContacts[_bindings[index].Index];
            return true;
        }
        contact = default;
        return false;
    }

    /// <summary>Final active contacts in capture order, available after processing.</summary>
    public ActiveContacts Active => new(this);

    /// <summary>Drops one binding immediately, without synthesizing an event. Allowed during processing.</summary>
    public bool Release(TSlot slot)
    {
        int index = Find(slot);
        if (index < 0) return false;
        _bindings.RemoveAt(index);
        Count--;
        return true;
    }

    /// <summary>Abandons all bindings and pending loss notifications without replaying the window.</summary>
    public void Reset()
    {
        RequireIdle();
        _bindings.Clear();
        Count = 0;
        _input = default;
    }

    private int Find(TSlot slot)
    {
        // Passing a value slot to ThrowIfNull boxes it under the debug JIT.
        if (!typeof(TSlot).IsValueType) ArgumentNullException.ThrowIfNull(slot);
        for (int i = 0; i < _bindings.Count; i++)
        {
            Binding binding = _bindings[i];
            if (binding.Index >= 0 && _comparer.Equals(binding.Slot, slot)) return i;
        }
        return -1;
    }

    private void RequireIdle()
    {
        if (_processing) throw new InvalidOperationException(SR.PointerProcessing);
    }

    internal bool TryCapture(long version, int index, PointerPress<TSlot> press, TSlot slot)
    {
        if (!_processing || version != _version || _captured || _input.WindowIndex != _window)
            throw new InvalidOperationException(SR.PointerPressExpired);
        if (IsOccupied(slot)) return false;
        _bindings.Add(new(slot, press, index));
        Count++;
        _captured = true;
        return true;
    }

    private void Begin(InputContext input)
    {
        RequireIdle();
        if (input.WindowIndex != 0)
        {
            if (input.WindowIndex == _window) throw new InvalidOperationException(SR.PointerWindowProcessed);
            _window = input.WindowIndex;
        }
        _input = input;
        _processing = true;

        // Both sequences follow press order. Only contacts carried over from the previous window can match.
        var contacts = input.PointerContacts;
        int carried = contacts.Count - contacts.Started.Count;
        int next = 0;
        for (int i = 0; i < _bindings.Count; i++)
        {
            Binding binding = _bindings[i];
            if (binding.Index < 0) continue;
            int index = next;
            while (index < carried && contacts[index].Id != binding.Id) index++;
            if (index == carried) MarkLost(i);
            else
            {
                _bindings[i] = binding with { Index = index };
                next = index + 1;
            }
        }
    }

    private void MarkLost(int index)
    {
        _bindings[index] = _bindings[index] with { Index = -1 };
        Count--;
    }

    public readonly ref struct Changes
    {
        private readonly PointerTracker<TSlot> _owner;
        private readonly InputContext _input;

        internal Changes(PointerTracker<TSlot> owner, InputContext input)
        {
            _owner = owner;
            _input = input;
        }

        public Enumerator GetEnumerator() => new(_owner, _input);
    }

    public ref struct Enumerator
    {
        private readonly PointerTracker<TSlot> _owner;
        private readonly PointerEventCollection _events;
        private readonly PointerContactCollection _contacts;
        private long _version;
        private int _nextPress;
        private int _nextEvent;
        private int _nextContact;

        internal Enumerator(PointerTracker<TSlot> owner, InputContext input)
        {
            owner.Begin(input);
            _owner = owner;
            _version = ++owner._version;
            _events = input.PointerEvents;
            _contacts = input.PointerContacts;
            _nextPress = _contacts.Count - _contacts.Started.Count;
        }

        public PointerChange<TSlot> Current { get; private set; }

        public bool MoveNext()
        {
            if (_version != _owner._version || !_owner._processing) throw new InvalidOperationException(SR.PointerCursorExpired);
            if (_owner._input.WindowIndex != 0 && _owner._input.WindowIndex != _owner._window)
            {
                _owner._processing = false;
                return false;
            }
            _version = ++_owner._version;
            _owner._captured = false;
            var bindings = _owner._bindings;
            if (bindings.Count > _owner.Count)
            {
                int lost = bindings.FindIndex(static b => b.Index < 0);
                Binding binding = bindings[lost];
                bindings.RemoveAt(lost);
                Current = new(binding.Slot, binding.Id);
                return true;
            }

            while (_nextEvent < _events.Count)
            {
                PointerEvent sample = _events[_nextEvent];
                if (sample.Kind == PointerEventKind.Down)
                {
                    _nextEvent++;
                    Current = new(_owner, _version, _nextPress, sample, _contacts[_nextPress].Id);
                    _nextPress++;
                    return true;
                }

                for (int i = 0; i < bindings.Count; i++)
                {
                    Binding binding = bindings[i];
                    if (binding.Index < _nextContact) continue;
                    if (binding.Pointer != sample.Pointer || (sample.Button.HasValue && sample.Button != binding.Button)) continue;
                    Current = new(binding.Slot, sample, _contacts[binding.Index]);
                    if (sample.Kind != PointerEventKind.Move)
                    {
                        bindings.RemoveAt(i);
                        _owner.Count--;
                        _nextEvent++;
                    }
                    else if (sample.Pointer.IsMouse)
                    {
                        // Release can remove any binding between two deliveries of a shared mouse move.
                        _nextContact = binding.Index + 1;
                    }
                    else _nextEvent++;
                    return true;
                }
                _nextContact = 0;
                _nextEvent++;
            }
            _owner._processing = false;
            return false;
        }

        public void Dispose()
        {
            if (!_owner._processing || _version != _owner._version) return;
            _owner._processing = false;
            if (_owner._input.WindowIndex != _owner._window) return;
            // An unread terminal sample is a loss, not a successful drop. Keep other fingers bound.
            for (int i = 0; i < _owner._bindings.Count; i++)
            {
                int index = _owner._bindings[i].Index;
                if (index >= 0 && !_contacts[index].Active) _owner.MarkLost(i);
            }
        }
    }

    public readonly ref struct ActiveContacts
    {
        private readonly PointerTracker<TSlot> _owner;

        internal ActiveContacts(PointerTracker<TSlot> owner) => _owner = owner;

        public Enumerator GetEnumerator() => new(_owner);

        public ref struct Enumerator
        {
            private readonly PointerTracker<TSlot> _owner;
            private List<Binding>.Enumerator _bindings;

            internal Enumerator(PointerTracker<TSlot> owner)
            {
                owner.RequireIdle();
                _owner = owner;
                _bindings = owner._bindings.GetEnumerator();
            }

            public (TSlot Slot, PointerContact Contact) Current { get; private set; }

            public bool MoveNext()
            {
                if (_owner._input.WindowIndex != _owner._window) return false;
                while (_bindings.MoveNext())
                {
                    Binding binding = _bindings.Current;
                    if (binding.Index < 0) continue;
                    Current = (binding.Slot, _owner._input.PointerContacts[binding.Index]);
                    return true;
                }
                return false;
            }
        }
    }
}

/// <summary>Tracks a single operation without requiring the caller to name a slot.</summary>
public sealed class PointerTracker
{
    private readonly PointerTracker<ValueTuple> _tracker = new();

    public bool IsOccupied => _tracker.Count != 0;
    public PointerTracker<ValueTuple>.Changes Process(InputContext input) => _tracker.Process(input);
    public bool TryGetActive(out PointerContact contact) => _tracker.TryGetActive(default, out contact);
    public bool Release() => _tracker.Release(default);
    public void Reset() => _tracker.Reset();
}

public static class PointerPress
{
    /// <summary>Captures a press for a single-operation tracker if unoccupied.</summary>
    public static bool TryCapture(this PointerPress<ValueTuple> press) => press.TryCapture(default);
}
