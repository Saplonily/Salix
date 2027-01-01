using System.Numerics;

namespace Salix;

public enum PointerContactState : byte
{
    Active,
    Released,
    Canceled
}

/// <summary>One touch or mouse button press, including its final sample in the window where it ends.</summary>
public readonly struct PointerContact
{
    public PointerContactId Id { get; internal init; }
    public PointerId Pointer { get; internal init; }
    public MouseButton? Button { get; internal init; }
    public TouchTool? Tool { get; internal init; }
    public float? Pressure { get; internal init; }

    /// <summary>Index in <see cref="InputContext.Events"/>, or null if the press began before this window.</summary>
    public int? StartEventIndex { get; internal init; }
    /// <summary>Index in <see cref="InputContext.Events"/>, or null while active.</summary>
    public int? EndEventIndex { get; internal init; }
    public PointerContactState State { get; internal init; }
    public bool Started => StartEventIndex.HasValue;
    public bool Active => State == PointerContactState.Active;
    public bool Released => State == PointerContactState.Released;
    public bool Canceled => State == PointerContactState.Canceled;

    public Vector2 StartPosition { get; internal init; }
    public Vector2 Position { get; internal init; }
    /// <summary>Net motion within the input window, including motion on release.</summary>
    public Vector2 Delta { get; internal init; }
    public Vector2 Displacement => Position - StartPosition;
    public float Distance => Displacement.Length();

    public double StartTimestampSeconds { get; internal init; }
    /// <summary>Input clock at the end of the pump while active, otherwise the final event time.</summary>
    public double TimestampSeconds { get; internal init; }
    public double DurationSeconds => Math.Max(0, TimestampSeconds - StartTimestampSeconds);

    internal PointerContact InView(Matrix3x2 transform, double now) => this with
    {
        TimestampSeconds = Active ? now : TimestampSeconds,
        StartPosition = Vector2.Transform(StartPosition, transform),
        Position = Vector2.Transform(Position, transform),
        Delta = Vector2.TransformNormal(Delta, transform)
    };
}
