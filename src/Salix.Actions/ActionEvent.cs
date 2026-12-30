using System.Collections.Immutable;
using System.Numerics;
using System.Runtime.InteropServices;

namespace Salix.Actions;

/// <summary>One semantic transition. Values describe the action at this event, not at the end of the window.</summary>
public readonly struct ActionEvent
{
    public InputAction Action { get; }
    public ActionEventKind Kind { get; }
    public int SourceEventIndex { get; }
    public bool Down { get; }
    public float AxisValue { get; }
    public Vector2 StickValue { get; }

    internal ActionEvent(ButtonAction action, int index, ActionEventKind kind)
    {
        Action = action;
        SourceEventIndex = index;
        Kind = kind;
        Down = action.Down;
    }

    internal ActionEvent(AxisAction action, int index)
    {
        Action = action;
        SourceEventIndex = index;
        Kind = ActionEventKind.ValueChanged;
        AxisValue = action.Value;
    }

    internal ActionEvent(StickAction action, int index)
    {
        Action = action;
        SourceEventIndex = index;
        Kind = ActionEventKind.ValueChanged;
        StickValue = action.Value;
    }
}

