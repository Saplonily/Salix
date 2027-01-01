using System.Numerics;

namespace Salix.Actions;

/// <summary>A press to route, a sample for a captured slot, or a lost binding without a sample.</summary>
public readonly ref struct PointerChange<TSlot> where TSlot : notnull
{
    private enum Form : byte { None, Press, Tracked, Lost }

    private readonly Form _form;
    private readonly PointerTracker<TSlot>? _owner;
    private readonly long _version;
    private readonly int _index;
    private readonly PointerEvent _sample;
    private readonly PointerContactId _id;
    private readonly TSlot? _slot;
    private readonly PointerContact _contact;

    internal PointerChange(PointerTracker<TSlot> owner, long version, int index, PointerEvent sample, PointerContactId id)
    {
        _form = Form.Press;
        _owner = owner;
        _version = version;
        _index = index;
        _sample = sample;
        _id = id;
    }

    internal PointerChange(TSlot slot, PointerEvent sample, PointerContact contact)
    {
        _form = Form.Tracked;
        _slot = slot;
        _sample = sample;
        _contact = contact;
    }

    internal PointerChange(TSlot slot, PointerContactId id)
    {
        _form = Form.Lost;
        _slot = slot;
        _id = id;
    }

    public bool TryGetPress(out PointerPress<TSlot> press)
    {
        press = _form == Form.Press ? new(_owner!, _version, _index, _sample, _id) : default;
        return _form == Form.Press;
    }

    public bool TryGetTracked(out TrackedPointer<TSlot> tracked)
    {
        tracked = _form == Form.Tracked ? new(_slot!, _sample, _contact) : default;
        return _form == Form.Tracked;
    }

    public bool TryGetLost(out LostPointer<TSlot> lost)
    {
        lost = _form == Form.Lost ? new(_slot!, _id) : default;
        return _form == Form.Lost;
    }
}

/// <summary>A down sample. Only the current, not yet captured press can be assigned to a slot.</summary>
public readonly ref struct PointerPress<TSlot> where TSlot : notnull
{
    private readonly PointerTracker<TSlot> _owner;
    private readonly long _version;
    private readonly int _index;

    internal PointerPress(PointerTracker<TSlot> owner, long version, int index, PointerEvent sample, PointerContactId id)
    {
        _owner = owner;
        _version = version;
        _index = index;
        Sample = sample;
        ContactId = id;
    }

    public PointerEvent Sample { get; }
    public PointerContactId ContactId { get; }
    public PointerId Pointer => Sample.Pointer;
    public MouseButton? Button => Sample.Button;
    public TouchTool? Tool => Sample.Tool;
    public float? Pressure => Sample.Pressure;
    public Vector2 Position => Sample.Position;
    public double TimestampSeconds => Sample.TimestampSeconds;

    /// <summary>Returns false if the slot is occupied, allowing another slot to be tried.</summary>
    public bool TryCapture(TSlot slot) => _owner.TryCapture(_version, _index, this, slot);
}

/// <summary>A captured move, release or cancellation at sample time, not the end of the window.</summary>
public readonly struct TrackedPointer<TSlot> where TSlot : notnull
{
    private readonly PointerContact _contact;

    internal TrackedPointer(TSlot slot, PointerEvent sample, PointerContact contact)
    {
        Slot = slot;
        Sample = sample;
        _contact = contact;
    }

    public TSlot Slot { get; }
    public PointerContactId ContactId => _contact.Id;
    public PointerEvent Sample { get; }
    public PointerId Pointer => Sample.Pointer;
    /// <summary>The captured button, including on mouse moves shared by multiple buttons.</summary>
    public MouseButton? Button => _contact.Button;
    public TouchTool? Tool => Sample.Tool;
    public float? Pressure => Sample.Pressure;
    public bool Moved => Sample.Kind == PointerEventKind.Move;
    public bool Released => Sample.Kind == PointerEventKind.Up;
    public bool Canceled => Sample.Kind == PointerEventKind.Cancel;
    public Vector2 Position => Sample.Position;
    public Vector2 Delta => Sample.Delta;
    public Vector2 StartPosition => _contact.StartPosition;
    public Vector2 Displacement => Position - StartPosition;
    public double TimestampSeconds => Sample.TimestampSeconds;
    public double StartTimestampSeconds => _contact.StartTimestampSeconds;
    public double DurationSeconds => Math.Max(0, TimestampSeconds - StartTimestampSeconds);

    /// <summary>Returns the window summary only when delivering its release or cancellation, never on an earlier move.</summary>
    public bool TryGetEnded(out PointerContact contact)
    {
        contact = Moved ? default : _contact;
        return !Moved;
    }
}

/// <summary>A binding whose contact disappeared without a delivered release or cancellation.</summary>
public readonly struct LostPointer<TSlot> where TSlot : notnull
{
    internal LostPointer(TSlot slot, PointerContactId id)
    {
        Slot = slot;
        ContactId = id;
    }

    public TSlot Slot { get; }
    public PointerContactId ContactId { get; }
}
