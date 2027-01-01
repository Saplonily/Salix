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
    internal long WindowIndex { get; private set; } = 1;
    private readonly List<uint> _textCharacters = [];
    private readonly List<InputEvent> _events = [];
    private Vector2 _previousMousePosition;
    private bool _inRelativeMode;

    internal IReadOnlyList<InputEvent> Events => _events;
    internal List<int> PointerEventIndices { get; } = [];
    internal PointerContactBuffer ContactBuffer { get; } = new();

    /// <summary>Monotonic input time sampled at the end of the event pump, in seconds.</summary>
    public double TimestampSeconds { get; internal set; }

    public PointerEventCollection PointerEvents => new InputContext(this).PointerEvents;
    public PointerContactCollection PointerContacts => new(this, Matrix3x2.Identity);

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
        ContactBuffer.Clear();
        ResetTransientState();
    }

    internal void ResetTransientState()
    {
        WindowIndex++;
        InitialState = _held;
        _pressed = _released = default;
        _previousMousePosition = MousePosition;
        MouseWheelDelta = default;
        RelativeMouseDelta = default;
        _textCharacters.Clear();
        _events.Clear();
        PointerEventIndices.Clear();
        ContactBuffer.BeginWindow();
    }

    internal void Apply(InputEvent item, PointerContactId contactId, bool preserveMotion = false)
    {
        int index = _events.Count;
        switch (item.Kind)
        {
        case InputEventKind.Key or InputEventKind.MouseButton or InputEventKind.MouseButtonCancel:
            InputState before = _held;
            if (!_held.Apply(item)) break;
            if (item.Kind != InputEventKind.MouseButtonCancel)
                _held.AccumulateEdges(before, ref _pressed, ref _released);
            if (item.Kind == InputEventKind.Key) break;
            if (item.IsDown) ContactBuffer.Start(contactId, item, index);
            else ContactBuffer.Update(ref item, index);
            PointerEventIndices.Add(index);
            break;
        case InputEventKind.TextInput:
            _textCharacters.Add(item.CodePoint);
            break;
        case InputEventKind.MouseMove:
            item = item with { Delta = ApplyMouseMove(item.Position, preserveMotion) };
            ContactBuffer.MoveMouse(item);
            PointerEventIndices.Add(index);
            break;
        case InputEventKind.MouseMoveRelative:
            _inRelativeMode = true;
            RelativeMouseDelta += item.Delta;
            break;
        case InputEventKind.MouseWheel:
            MouseWheelDelta += item.Delta;
            break;
        case InputEventKind.TouchDown:
            ContactBuffer.Start(contactId, item, index);
            PointerEventIndices.Add(index);
            break;
        case InputEventKind.TouchMove or InputEventKind.TouchUp or InputEventKind.TouchCancel:
            if (!ContactBuffer.Update(ref item, index)) return;
            PointerEventIndices.Add(index);
            break;
        }
        _events.Add(item);
    }

    private Vector2 ApplyMouseMove(Vector2 position, bool preserveMotion)
    {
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
        return delta;
    }

    internal void ClearHeldState()
    {
        WindowIndex++;
        InitialState = _held = _pressed = _released = default;
        RelativeMouseDelta = default;
        ContactBuffer.Clear();
        PointerEventIndices.Clear();
        _events.Clear();
    }
}
