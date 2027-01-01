using Android.Views;

namespace Salix.Platform.Android;

/// <summary>Wraps a borrowed Surface. Deliver surface, focus and keyboard changes on the game thread.</summary>
public sealed class AndroidPlatformBackend : IPlatformBackend
{
    private readonly AndroidWindow _window;
    private readonly Queue<Action<IPlatformEventSink>> _events = new();
    private bool _initialized;
    private bool _created;
    private bool _pendingResize;
    private bool _disposed;

    public AndroidPlatformBackend(Surface surface, int width, int height, float dpiScale, bool focused)
    {
        ArgumentNullException.ThrowIfNull(surface);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        _window = new AndroidWindow(surface, width, height, dpiScale, focused);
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
        _pendingResize = true;
    }

    /// <summary>Releases the borrowed window surface synchronously without destroying game resources.</summary>
    public void DetachSurface()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!_created) throw new InvalidOperationException(SR.WindowRequired);
        if (_window.IsMinimized) return;
        _window.Context.Detach();
        _window.ClientWidth = _window.ClientHeight = 0;
        _pendingResize = false;
        _events.Clear();
    }

    public void SetFocus(bool focused)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_window.IsFocused == focused) return;
        _window.IsFocused = focused;
        _events.Enqueue(sink => sink.OnWindowFocusChanged(focused));
    }

    public void QueueKey(KeyCode key, bool down, bool repeat, int unicodeChar)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!_window.IsFocused || _window.IsMinimized) return;
        _events.Enqueue(sink =>
        {
            sink.OnKeyEvent(key, down, repeat);
            if (down && unicodeChar >= 32 && unicodeChar != 127 && System.Text.Rune.IsValid(unicodeChar))
                sink.OnTextInput((uint)unicodeChar);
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
        while (_events.TryDequeue(out Action<IPlatformEventSink>? dispatch)) dispatch(eventSink);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _events.Clear();
        _window.Dispose();
    }
}
