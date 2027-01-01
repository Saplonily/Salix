using System.Numerics;

namespace Salix;

public enum PointerEventKind : byte
{
    Down,
    Move,
    Up,
    Cancel
}

/// <summary>An absolute pointer sample. A mouse move applies to the pointer, not to a particular button.</summary>
public readonly struct PointerEvent
{
    private readonly InputEvent _source;

    /// <summary>Index in the original <see cref="InputContext.Events"/> sequence.</summary>
    public int EventIndex { get; }
    public PointerId Pointer => _source.Pointer;
    public PointerEventKind Kind => _source.Kind switch
    {
        InputEventKind.MouseButton => _source.IsDown ? PointerEventKind.Down : PointerEventKind.Up,
        InputEventKind.TouchDown => PointerEventKind.Down,
        InputEventKind.TouchUp => PointerEventKind.Up,
        InputEventKind.MouseButtonCancel or InputEventKind.TouchCancel => PointerEventKind.Cancel,
        _ => PointerEventKind.Move
    };
    public MouseButton? Button => _source.Kind is InputEventKind.MouseButton or InputEventKind.MouseButtonCancel ? _source.Button : null;
    public TouchTool? Tool => Pointer.Type == PointerType.Touch ? _source.TouchTool : null;
    public float? Pressure => _source.Pressure;
    public Vector2 Position => _source.Position;
    public Vector2 Delta => _source.Delta;
    public double TimestampSeconds => _source.TimestampSeconds;

    internal PointerEvent(InputEvent source, int eventIndex)
    {
        _source = source;
        EventIndex = eventIndex;
    }
}
