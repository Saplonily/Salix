using System.Numerics;

namespace Salix;

/// <summary>A live, read-only view of one input window in a chosen coordinate space.</summary>
public readonly struct InputContext
{
    private readonly Input? _input;
    private readonly Matrix3x2 _transform;

    /// <summary>An input view with no held controls, movement, text, or events.</summary>
    public static InputContext Empty => default;

    /// <summary>Views the supplied input in its original coordinates.</summary>
    public InputContext(Input input)
    {
        ArgumentNullException.ThrowIfNull(input);
        _input = input;
        _transform = Matrix3x2.Identity;
    }

    private InputContext(Input input, Matrix3x2 transform)
    {
        _input = input;
        _transform = transform;
    }

    /// <summary>Maps positions from this view's coordinates to a new space. Translation does not affect motion.</summary>
    public InputContext Transformed(Matrix3x2 transform)
        => _input is null ? Empty : new InputContext(_input, _transform * transform);

    /// <summary>Sequence number within this input stream. Changes when transients are cleared; zero for empty input.</summary>
    public long WindowIndex => _input?.WindowIndex ?? 0;

    /// <summary>Monotonic input time sampled at the end of the event pump, in seconds.</summary>
    public double TimestampSeconds => _input?.TimestampSeconds ?? 0;

    public PointerEventCollection PointerEvents => new(Events, _input?.PointerEventIndices);

    public PointerContactCollection PointerContacts => new(_input, _transform);

    public Vector2 MousePosition => _input is null ? default : Vector2.Transform(_input.MousePosition, _transform);

    public Vector2 MouseDelta => _input is null ? default : Vector2.TransformNormal(_input.MouseDelta, _transform);

    public Vector2 RelativeMouseDelta => _input is null ? default : Vector2.TransformNormal(_input.RelativeMouseDelta, _transform);

    public Vector2 MouseWheelDelta => _input?.MouseWheelDelta ?? default;

    public IReadOnlyList<uint> TextCharacters => _input?.TextCharacters ?? Array.Empty<uint>();

    /// <summary>Platform input events in delivery order, with positions and motion in this view's coordinates.</summary>
    public InputEventCollection Events => new(_input?.Events, _transform);

    /// <summary>Held keys and buttons immediately before the first event in this window.</summary>
    public InputState InitialState => _input?.InitialState ?? default;

    public bool IsKeyDown(KeyCode key) => _input?.IsKeyDown(key) ?? false;

    public bool IsKeyPressed(KeyCode key) => _input?.IsKeyPressed(key) ?? false;

    public bool IsKeyReleased(KeyCode key) => _input?.IsKeyReleased(key) ?? false;

    public bool IsMouseButtonDown(MouseButton button) => _input?.IsMouseButtonDown(button) ?? false;

    public bool IsMouseButtonPressed(MouseButton button) => _input?.IsMouseButtonPressed(button) ?? false;

    public bool IsMouseButtonReleased(MouseButton button) => _input?.IsMouseButtonReleased(button) ?? false;
}
