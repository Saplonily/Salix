using System.Numerics;

namespace Salix;

/// <summary>
/// Input state accumulated from platform events. Press and release queries include quick taps even if the
/// key or button is no longer held when the state is read.
/// </summary>
public sealed class Input
{
    private InputState _held;
    private InputState _pressed;
    private InputState _released;
    internal InputState InitialState { get; private set; }
    private readonly List<uint> _textCharacters = [];
    private readonly List<InputEvent> _events = [];
    private Vector2 _previousMousePosition;
    private bool _inRelativeMode;

    internal IReadOnlyList<InputEvent> Events => _events;

    /// <summary>Client-area coordinates with a top-left origin, in physical pixels.</summary>
    public Vector2 MousePosition { get; private set; }

    /// <summary>Mouse movement during this frame, in physical pixels.</summary>
    public Vector2 MouseDelta => MousePosition - _previousMousePosition;

    /// <summary>
    /// Mouse movement accumulated this frame while the cursor is captured, in the platform's relative motion units.
    /// The value does not wrap or stop at the window edge.
    /// </summary>
    public Vector2 RelativeMouseDelta { get; private set; }

    /// <summary>Wheel delta accumulated during this frame.</summary>
    public Vector2 MouseWheelDelta { get; private set; }

    /// <summary>UTF-32 code points typed during this frame.</summary>
    public IReadOnlyList<uint> TextCharacters => _textCharacters;

    /// <summary>Whether the key is held down. A generic modifier (Shift/Control/Alt) also reports true when either side key is down.</summary>
    public bool IsKeyDown(KeyCode key) => _held.IsKeyDown(key);

    /// <summary>Whether a press happened this frame. A quick tap that is pressed and released within one frame also returns true.</summary>
    public bool IsKeyPressed(KeyCode key) => _pressed.IsKeyDown(key);

    /// <summary>Whether a release happened this frame.</summary>
    public bool IsKeyReleased(KeyCode key) => _released.IsKeyDown(key);

    public bool IsMouseButtonDown(MouseButton button) => _held.IsMouseButtonDown(button);

    public bool IsMouseButtonPressed(MouseButton button) => _pressed.IsMouseButtonDown(button);

    public bool IsMouseButtonReleased(MouseButton button) => _released.IsMouseButtonDown(button);

    internal void Reset()
    {
        _held = default;
        ResetTransientState();
    }

    internal void ResetTransientState()
    {
        InitialState = _held;
        _pressed = _released = default;
        _previousMousePosition = MousePosition;
        MouseWheelDelta = default;
        RelativeMouseDelta = default;
        _textCharacters.Clear();
        _events.Clear();
    }

    internal void ApplyKeyEvent(KeyCode key, bool isDown, bool isRepeat)
    {
        ApplyButtonEvent(new InputEvent
        {
            Kind = InputEventKind.Key,
            Position = MousePosition,
            Key = key,
            IsDown = isDown,
            IsRepeat = isDown && isRepeat
        });
    }

    internal void ApplyMouseMove(float x, float y, bool preserveMotion = false)
    {
        Vector2 position = new(x, y);
        Vector2 delta = position - MousePosition;
        if (_inRelativeMode)
        {
            // Reanchoring is not motion. The fixed window must retain movement awaiting its next step.
            _inRelativeMode = false;
            _previousMousePosition = preserveMotion ? position - MouseDelta : position;
            if (!preserveMotion)
            {
                RelativeMouseDelta = default;
            }

            delta = default;
        }

        MousePosition = position;
        _events.Add(new InputEvent { Kind = InputEventKind.MouseMove, Position = position, Delta = delta });
    }

    internal void ApplyRelativeMouseMove(float deltaX, float deltaY)
    {
        _inRelativeMode = true;
        Vector2 delta = new(deltaX, deltaY);
        RelativeMouseDelta += delta;
        _events.Add(new InputEvent { Kind = InputEventKind.MouseMoveRelative, Position = MousePosition, Delta = delta });
    }

    /// <summary>Drops held and edge-triggered key/button state, for example after the window loses focus and releases are never delivered.</summary>
    internal void ClearHeldState()
    {
        InitialState = _held = _pressed = _released = default;
        RelativeMouseDelta = default;
        _events.Clear();
    }

    internal void ApplyMouseButton(MouseButton button, bool isDown)
    {
        ApplyButtonEvent(new InputEvent { Kind = InputEventKind.MouseButton, Position = MousePosition, Button = button, IsDown = isDown });
    }

    internal void ApplyMouseWheel(float deltaX, float deltaY)
    {
        Vector2 delta = new(deltaX, deltaY);
        MouseWheelDelta += delta;
        _events.Add(new InputEvent { Kind = InputEventKind.MouseWheel, Position = MousePosition, Delta = delta });
    }

    internal void ApplyTextInput(uint utf32CodePoint)
    {
        _textCharacters.Add(utf32CodePoint);
        _events.Add(new InputEvent { Kind = InputEventKind.TextInput, Position = MousePosition, CodePoint = utf32CodePoint });
    }

    private void ApplyButtonEvent(in InputEvent item)
    {
        _events.Add(item);
        InputState before = _held;
        if (_held.Apply(item))
        {
            _held.AccumulateEdges(before, ref _pressed, ref _released);
        }
    }
}
