using Android.Views;

namespace Salix.Platform.Android;

/// <summary>Wraps a borrowed Surface. Deliver surface, focus and input changes on the game thread.</summary>
public sealed class AndroidPlatformBackend : IPlatformBackend
{
    private readonly AndroidWindow _window;
    private readonly Queue<PendingEvent> _events = new();

    private readonly struct PendingEvent
    {
        public InputEventKind? Kind { get; init; }
        public double? Timestamp { get; init; }
        public bool Focused { get; init; }
        public KeyCode Key { get; init; }
        public bool Down { get; init; }
        public bool Repeat { get; init; }
        public int UnicodeChar { get; init; }
        public int Id { get; init; }
        public float X { get; init; }
        public float Y { get; init; }
        public TouchTool Tool { get; init; }
        public float? Pressure { get; init; }

        public void Dispatch(IPlatformEventSink sink)
        {
            switch (Kind)
            {
            case null:
                sink.OnWindowFocusChanged(Focused);
                break;
            case InputEventKind.Key:
                sink.OnKeyEvent(Key, Down, Repeat, Timestamp);
                if (Down && UnicodeChar >= 32 && UnicodeChar != 127 && System.Text.Rune.IsValid(UnicodeChar))
                    sink.OnTextInput((uint)UnicodeChar, Timestamp);
                break;
            case InputEventKind.TouchDown:
                sink.OnTouchDown(Id, X, Y, Tool, Pressure, Timestamp);
                break;
            case InputEventKind.TouchMove:
                sink.OnTouchMove(Id, X, Y, Pressure, Timestamp);
                break;
            case InputEventKind.TouchUp:
                sink.OnTouchUp(Id, X, Y, Pressure, Timestamp);
                break;
            case InputEventKind.TouchCancel:
                sink.OnTouchCancel(Id, Timestamp);
                break;
            }
        }
    }

    private bool _initialized;
    private bool _created;
    private bool _pendingResize;
    private bool _disposed;

    public AndroidPlatformBackend(Surface surface, int width, int height, float dpiScale, bool focused)
        : this(surface, width, height, dpiScale, focused, null) { }

    public AndroidPlatformBackend(Surface surface, int width, int height, float dpiScale, bool focused, IBackNavigation? backNavigation)
    {
        ArgumentNullException.ThrowIfNull(surface);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        _window = new AndroidWindow(surface, width, height, dpiScale, focused) { BackNavigation = backNavigation };
    }

    public string Name => "Android";

    /// <summary>True when an EGL operation reported EGL_CONTEXT_LOST, including during a failed Tick.</summary>
    public bool ContextLost => _window.Context.IsLost;

    public void Initialize()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _initialized = true;
    }

    public IPlatformWindow CreateWindow(in WindowOptions options)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!_initialized) throw new InvalidOperationException(SR.InitializeRequired);
        if (_created) throw new InvalidOperationException(SR.SingleWindowOnly);
        _created = true;
        _window.Title = options.Title;
        return _window;
    }

    /// <summary>Updates the current holder's dimensions or binds its new surface after a detach.</summary>
    public void SurfaceChanged(Surface surface, int width, int height, float dpiScale)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(surface);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        if (!_created) throw new InvalidOperationException(SR.WindowRequired);
        if (_window.IsMinimized) _window.Context.Attach(surface);
        _window.ClientWidth = width;
        _window.ClientHeight = height;
        _window.DpiScale = dpiScale;
        _window.SafeArea = new(0, 0, width, height);
        _pendingResize = true;
    }

    /// <summary>Updates the UI bounds in surface pixels without resizing the backbuffer.</summary>
    public void SetSafeArea(System.Drawing.Rectangle safeArea)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (safeArea.X < 0 || safeArea.Y < 0 || safeArea.Width < 0 || safeArea.Height < 0 ||
            safeArea.X > _window.ClientWidth - safeArea.Width || safeArea.Y > _window.ClientHeight - safeArea.Height)
            throw new ArgumentOutOfRangeException(nameof(safeArea));
        _window.SafeArea = safeArea;
    }

    /// <summary>Releases the borrowed window surface synchronously without destroying game resources.</summary>
    public void DetachSurface()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!_created) throw new InvalidOperationException(SR.WindowRequired);
        if (_window.IsMinimized) return;
        _window.Context.Detach();
        _window.ClientWidth = _window.ClientHeight = 0;
        _window.SafeArea = default;
        _pendingResize = false;
        _events.Clear();
    }

    public void SetFocus(bool focused)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_window.IsFocused == focused) return;
        _window.IsFocused = focused;
        _events.Enqueue(new PendingEvent { Focused = focused });
    }

    public void QueueKey(KeyCode key, bool down, bool repeat, int unicodeChar, double? timestampSeconds = null)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!_window.IsFocused || _window.IsMinimized) return;
        _events.Enqueue(new PendingEvent
        {
            Kind = InputEventKind.Key, Key = key, Down = down, Repeat = repeat,
            UnicodeChar = unicodeChar, Timestamp = timestampSeconds
        });
    }

    public void QueueTouch(InputEventKind kind, int id, float x, float y, TouchTool tool, float? pressure, double timestampSeconds)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!_window.IsFocused || _window.IsMinimized) return;
        if (kind is not (InputEventKind.TouchDown or InputEventKind.TouchMove or InputEventKind.TouchUp or InputEventKind.TouchCancel))
            throw new ArgumentOutOfRangeException(nameof(kind));
        _events.Enqueue(new PendingEvent
        {
            Kind = kind, Id = id, X = x, Y = y, Tool = tool, Pressure = pressure, Timestamp = timestampSeconds
        });
    }

    /// <summary>Discards pending input when the session suspends, retaining the latest surface dimensions.</summary>
    public void DiscardPendingInput()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _events.Clear();
    }

    public void PumpEvents(IPlatformEventSink eventSink)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_pendingResize)
        {
            _pendingResize = false;
            eventSink.OnWindowResized(_window.ClientWidth, _window.ClientHeight);
        }
        while (_events.TryDequeue(out PendingEvent item)) item.Dispatch(eventSink);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _events.Clear();
        _window.Dispose();
    }
}
