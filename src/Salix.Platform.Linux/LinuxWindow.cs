using System.Diagnostics;
using System.Text;
using System.Text.Unicode;

namespace Salix.Platform.Linux;

/// <summary>X11 window and non-blocking event pump for the Linux platform backend.</summary>
internal sealed unsafe class LinuxWindow : IPlatformWindow
{
    private const nint None = 0;
    private const nint MinimumSizeHint = 1 << 4;
    private const nint MaximumSizeHint = 1 << 5;

    private readonly X11Runtime _runtime;
    private readonly nint _root;
    private readonly nint _netSupported;
    private readonly nint _netWmState;
    private readonly nint _netWmStateFullscreen;
    private readonly bool _resizable;
    private readonly LinuxOpenGLContext _openGlContext;
    private readonly Queue<PendingEvent> _pendingEvents = new();
    private readonly HashSet<int> _pressedKeycodes = [];

    private nint _window;
    private nint _colormap;
    private nint _wmDeleteWindow;
    private nint _wmProtocols;
    private double _protocolsTimestampSeconds;
    private double? _serverTimeOriginSeconds;
    private nint _invisibleCursor;
    private string _title;
    private WindowMode _initialMode;
    private WindowMode _mode;
    private bool _canChangeMode;
    private int _clientWidth;
    private int _clientHeight;
    private bool _showRequested;
    private bool _hasMapped;
    private bool _hasMousePosition;
    private bool _cursorCaptured;
    private bool _warpingPointer;
    private int _captureCenterX;
    private int _captureCenterY;
    private bool _isFocused;
    private bool _isMinimized;
    private bool _isClosing;
    private bool _disposed;

    internal LinuxWindow(X11Runtime runtime, WindowOptions options)
    {
        _runtime = runtime;
        _title = options.Title;
        _initialMode = options.Mode;
        _clientWidth = options.Width;
        _clientHeight = options.Height;
        _resizable = options.Resizable;
        _openGlContext = new LinuxOpenGLContext(runtime, this);

        nint display = runtime.Display;
        _root = X11.XDefaultRootWindow(display);
        _netSupported = X11.XInternAtom(display, "_NET_SUPPORTED", 0);
        _netWmState = X11.XInternAtom(display, "_NET_WM_STATE", 0);
        _netWmStateFullscreen = X11.XInternAtom(display, "_NET_WM_STATE_FULLSCREEN", 0);
        X11.XSelectInput(display, _root, X11.PropertyChangeMask);
        RefreshModeSupport();
    }

    public NativeWindowHandle NativeHandle
    {
        get
        {
            VerifyAccess();

            if (_window == 0)
            {
                throw new InvalidOperationException(SR.NativeWindowNotCreated);
            }

            return new NativeWindowHandle(NativePlatformKind.X11, _window, _runtime.Display);
        }
    }

    public int ClientWidth
    {
        get
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_window == 0)
            {
                throw new InvalidOperationException(SR.NativeWindowNotCreated);
            }

            return _clientWidth;
        }
    }

    public int ClientHeight
    {
        get
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_window == 0)
            {
                throw new InvalidOperationException(SR.NativeWindowNotCreated);
            }

            return _clientHeight;
        }
    }

    public float DpiScale
    {
        get
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return 1.0f;
        }
    }

    public bool IsFocused => _isFocused;

    public bool IsCursorCaptured => _cursorCaptured;

    public bool IsMinimized => _isMinimized;

    public bool IsClosing => _isClosing;

    internal nint X11Handle => _window;

    public string Title
    {
        get
        {
            VerifyAccess();
            return _title;
        }
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            VerifyAccess();

            _title = value;
            if (_window != 0)
            {
                SetNativeTitle();
                X11.XFlush(_runtime.Display);
            }
        }
    }

    public WindowMode Mode
    {
        get
        {
            VerifyAccess();
            return _mode;
        }
    }

    public bool CanChangeMode
    {
        get
        {
            VerifyAccess();
            return _canChangeMode;
        }
    }

    public bool TrySetMode(WindowMode mode)
    {
        VerifyAccess();
        if (!Enum.IsDefined(mode))
        {
            throw new ArgumentOutOfRangeException(nameof(mode));
        }

        if (_window == 0 || !_showRequested)
        {
            if (mode == WindowMode.BorderlessFullscreen && !_canChangeMode)
            {
                return false;
            }

            _initialMode = mode;
            return true;
        }

        if (!_canChangeMode)
        {
            return mode == _mode;
        }

        // Explicit add/remove also lets a request supersede one the WM has not processed yet.
        X11.XEvent request = new()
        {
            ClientMessageEvent = new X11.XClientMessageEvent
            {
                Type = X11.ClientMessage,
                Display = _runtime.Display,
                Window = _window,
                MessageType = _netWmState,
                Format = 32,
                Data0 = mode == WindowMode.BorderlessFullscreen ? 1 : 0,
                Data1 = _netWmStateFullscreen,
                Data3 = 1 // EWMH source: application
            }
        };
        if (X11.XSendEvent(_runtime.Display, _root, 0, X11.SubstructureRedirectMask | X11.SubstructureNotifyMask, &request) == 0)
        {
            return false;
        }

        X11.XFlush(_runtime.Display);
        return true;
    }

    public void SetCursorCaptured(bool captured)
    {
        VerifyAccess();

        if (captured == _cursorCaptured)
        {
            return;
        }

        if (captured)
        {
            if (!_isFocused || _window == 0)
            {
                return;
            }

            EnterCursorCapture();
        }
        else
        {
            ExitCursorCapture(recenter: true);
        }
    }

    public void Resize(int width, int height)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        _runtime.EnsureMainThread();

        if (_mode == WindowMode.BorderlessFullscreen)
        {
            return;
        }

        if (_window == 0)
        {
            _clientWidth = width;
            _clientHeight = height;
            return;
        }

        X11.XResizeWindow(_runtime.Display, _window, width, height);
        X11.XFlush(_runtime.Display);
    }

    public void Show()
    {
        VerifyAccess();

        if (_window != 0)
        {
            MapWindow(firstMap: !_showRequested);
            X11.XFlush(_runtime.Display);
        }

        _showRequested = true;
    }

    public TFeature? GetFeature<TFeature>() where TFeature : class
        => _openGlContext as TFeature;

    internal void PumpEvents(IPlatformEventSink eventSink)
    {
        _runtime.EnsureMainThread();

        X11.XEvent eventData = default;
        while (X11.XPending(_runtime.Display) > 0)
        {
            X11.XNextEvent(_runtime.Display, &eventData);
            if (eventData.AnyEvent.Window == _window)
            {
                HandleEvent(ref eventData);
            }
            else if (eventData.Type == X11.PropertyNotify && eventData.PropertyEvent.Window == _root
                && eventData.PropertyEvent.Atom == _netSupported)
            {
                RefreshModeSupport();
            }
        }

        DispatchPendingEvents(eventSink);
    }

    internal void CreateNativeWindow(in X11.XVisualInfo visual)
    {
        _runtime.EnsureMainThread();

        nint display = _runtime.Display;
        _colormap = X11.XCreateColormap(display, _root, visual.Visual, X11.AllocNone);
        if (_colormap == 0)
        {
            throw new SalixBackendException(SR.WindowCreationFailed);
        }

        X11.XSetWindowAttributes attributes = new()
        {
            Colormap = _colormap,
            EventMask = (nint)(X11.KeyPressMask | X11.KeyReleaseMask | X11.ButtonPressMask
                | X11.ButtonReleaseMask | X11.PointerMotionMask | X11.StructureNotifyMask | X11.FocusChangeMask
                | X11.PropertyChangeMask)
        };

        nint window = X11.XCreateWindow(
            display,
            _root,
            0,
            0,
            _clientWidth,
            _clientHeight,
            0,
            visual.Depth,
            X11.InputOutput,
            visual.Visual,
            (nuint)(X11.CWColormap | X11.CWEventMask),
            ref attributes);

        if (window == 0)
        {
            X11.XFreeColormap(display, _colormap);
            _colormap = 0;
            throw new SalixBackendException(SR.WindowCreationFailed);
        }

        _window = window;
        _wmDeleteWindow = X11.XInternAtom(display, "WM_DELETE_WINDOW", 0);
        _wmProtocols = X11.XInternAtom(display, "WM_PROTOCOLS", 0);
        X11.XSelectInput(display, window, attributes.EventMask);
        SetNativeTitle();
        SetResizeHints();
        X11.XkbSetDetectableAutoRepeat(display, 1, 0);

        // The focus round trip brackets our WM_PROTOCOLS change. Its PropertyNotify supplies server time before mapping.
        _serverTimeOriginSeconds = null;
        nint[] protocols = [_wmDeleteWindow];
        long start = Stopwatch.GetTimestamp();
        X11.XSetWMProtocols(display, window, protocols, protocols.Length);
        _isFocused = GetInputFocus() == window;
        _protocolsTimestampSeconds = (start + (Stopwatch.GetTimestamp() - start) * 0.5) / Stopwatch.Frequency;
        _isMinimized = false;

        if (_showRequested)
        {
            MapWindow(firstMap: true);
        }

        X11.XFlush(display);
    }

    internal void DestroyNativeWindow()
    {
        if (_window == 0)
        {
            return;
        }

        if (_cursorCaptured)
        {
            ExitCursorCapture(recenter: false);
        }

        nint window = _window;
        _window = 0;
        _hasMapped = false;
        _mode = WindowMode.Windowed;
        X11.XDestroyWindow(_runtime.Display, window);

        if (_colormap != 0)
        {
            X11.XFreeColormap(_runtime.Display, _colormap);
            _colormap = 0;
        }

        X11.XFlush(_runtime.Display);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _runtime.EnsureMainThread();

        _disposed = true;
        _pendingEvents.Clear();
        _pressedKeycodes.Clear();

        X11.XSelectInput(_runtime.Display, _root, 0);
        _openGlContext.Dispose();
        DestroyNativeWindow();
    }

    private void VerifyAccess()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _runtime.EnsureMainThread();
    }

    private void RefreshModeSupport()
    {
        _canChangeMode = X11.PropertyContainsAtoms(_runtime.Display, _root, _netSupported, _netWmState, _netWmStateFullscreen);
    }

    private void MapWindow(bool firstMap)
    {
        if (firstMap && _initialMode == WindowMode.BorderlessFullscreen && _canChangeMode)
        {
            nint fullscreen = _netWmStateFullscreen;
            X11.XChangeProperty(_runtime.Display, _window, _netWmState, X11.XAAtom, 32, X11.PropModeAppend, (nint)(&fullscreen), 1);
        }

        X11.XMapWindow(_runtime.Display, _window);
    }

    private void RefreshMode()
    {
        _mode = X11.PropertyContainsAtoms(_runtime.Display, _window, _netWmState, _netWmStateFullscreen)
            ? WindowMode.BorderlessFullscreen
            : WindowMode.Windowed;
    }

    private void HandleEvent(ref X11.XEvent eventData)
    {
        switch (eventData.Type)
        {
        case X11.ConfigureNotify:
            HandleConfigure(eventData.ConfigureEvent);
            break;
        case X11.ClientMessage:
            if (eventData.ClientMessageEvent.MessageType == _wmProtocols
                && eventData.ClientMessageEvent.Data0 == _wmDeleteWindow)
            {
                _isClosing = true;
                _pendingEvents.Enqueue(new PendingEvent { Kind = WindowEventKind.Closing });
            }
            break;
        case X11.FocusIn:
            HandleFocus(true);
            break;
        case X11.FocusOut:
            HandleFocus(false);
            break;
        case X11.PropertyNotify:
            if (_serverTimeOriginSeconds is null && eventData.PropertyEvent.Atom == _wmProtocols && eventData.PropertyEvent.SendEvent == 0)
            {
                _serverTimeOriginSeconds = _protocolsTimestampSeconds - unchecked((uint)eventData.PropertyEvent.Time) / 1000.0;
            }

            // The pre-map property is our own hint, not yet the WM's reported state.
            if (_hasMapped && eventData.PropertyEvent.Atom == _netWmState)
            {
                RefreshMode();
            }
            break;
        case X11.MapNotify:
            _hasMapped = true;
            RefreshMode();
            _isMinimized = false;
            _pendingEvents.Enqueue(new PendingEvent { Kind = WindowEventKind.Minimized, Flag = false });
            break;
        case X11.UnmapNotify:
            _isMinimized = true;
            if (_cursorCaptured)
            {
                ExitCursorCapture(recenter: false);
            }

            _pendingEvents.Enqueue(new PendingEvent { Kind = WindowEventKind.Minimized, Flag = true });
            break;
        case X11.DestroyNotify:
            _isClosing = true;
            _pendingEvents.Enqueue(new PendingEvent { Kind = WindowEventKind.Closing });
            break;
        case X11.KeyPress:
            HandleKeyPress(eventData.KeyEvent);
            break;
        case X11.KeyRelease:
            HandleKeyRelease(eventData.KeyEvent);
            break;
        case X11.MotionNotify:
            HandleMotion(eventData.MotionEvent);
            break;
        case X11.ButtonPress:
            HandleButton(eventData.ButtonEvent, isDown: true);
            break;
        case X11.ButtonRelease:
            HandleButton(eventData.ButtonEvent, isDown: false);
            break;
        }
    }

    private void HandleConfigure(X11.XConfigureEvent configure)
    {
        if (configure.Width <= 0 || configure.Height <= 0
            || configure.Width == _clientWidth && configure.Height == _clientHeight)
        {
            return;
        }

        _clientWidth = configure.Width;
        _clientHeight = configure.Height;
        if (_cursorCaptured)
        {
            _captureCenterX = _clientWidth / 2;
            _captureCenterY = _clientHeight / 2;
            WarpPointerToCaptureCenter();
        }

        _pendingEvents.Enqueue(new PendingEvent
        {
            Kind = WindowEventKind.Resized,
            IntA = configure.Width,
            IntB = configure.Height
        });
    }

    private void HandleFocus(bool focused)
    {
        _isFocused = focused;
        if (!focused && _cursorCaptured)
        {
            ExitCursorCapture(recenter: false);
        }

        _pendingEvents.Enqueue(new PendingEvent { Kind = WindowEventKind.FocusChanged, Flag = focused });
    }

    private double? GetTimestampSeconds(nint time, int sendEvent)
    {
        if (_serverTimeOriginSeconds is not double origin || (sendEvent != 0 && time == X11.CurrentTime))
        {
            return null;
        }

        // Choose the closest 32-bit epoch even after an idle period spanning multiple wraps.
        long now = (long)((Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency - origin) * 1000);
        int delta = unchecked((int)((uint)time - (uint)now));
        return origin + (now + delta) / 1000.0;
    }

    private void HandleKeyPress(X11.XKeyEvent keyEvent)
    {
        double? timestampSeconds = GetTimestampSeconds(keyEvent.Time, keyEvent.SendEvent);
        bool isRepeat = !_pressedKeycodes.Add(keyEvent.KeyCode);
        KeyCode key = LinuxKeyMap.Map(keyEvent.KeyCode);
        if (key != KeyCode.Unknown)
        {
            _pendingEvents.Enqueue(new PendingEvent
            {
                Kind = WindowEventKind.Key,
                Key = key,
                Flag = true,
                IsRepeat = isRepeat,
                TimestampSeconds = timestampSeconds
            });
        }

        EmitTextInput(keyEvent, timestampSeconds);
    }

    private void HandleKeyRelease(X11.XKeyEvent keyEvent)
    {
        if (IsAutoRepeatRelease(keyEvent))
        {
            return;
        }

        _pressedKeycodes.Remove(keyEvent.KeyCode);
        KeyCode key = LinuxKeyMap.Map(keyEvent.KeyCode);
        if (key != KeyCode.Unknown)
        {
            _pendingEvents.Enqueue(new PendingEvent
            {
                Kind = WindowEventKind.Key,
                Key = key,
                Flag = false,
                TimestampSeconds = GetTimestampSeconds(keyEvent.Time, keyEvent.SendEvent)
            });
        }
    }

    private void EmitTextInput(X11.XKeyEvent keyEvent, double? timestampSeconds)
    {
        byte* buffer = stackalloc byte[64];
        int length = X11.XLookupString(&keyEvent, buffer, 64, out _, 0);
        if (length <= 0)
        {
            return;
        }

        string text = Encoding.UTF8.GetString(new ReadOnlySpan<byte>(buffer, length));
        foreach (Rune rune in text.EnumerateRunes())
        {
            if (!Rune.IsControl(rune))
            {
                _pendingEvents.Enqueue(new PendingEvent
                {
                    Kind = WindowEventKind.Text,
                    CodePoint = (uint)rune.Value,
                    TimestampSeconds = timestampSeconds
                });
            }
        }
    }

    private void HandleMotion(in X11.XMotionEvent motion)
    {
        int x = motion.X;
        int y = motion.Y;
        double? timestampSeconds = GetTimestampSeconds(motion.Time, motion.SendEvent);
        if (_cursorCaptured)
        {
            if (_warpingPointer && x == _captureCenterX && y == _captureCenterY)
            {
                _warpingPointer = false;
                return;
            }

            float deltaX = x - _captureCenterX;
            float deltaY = y - _captureCenterY;
            if (deltaX != 0 || deltaY != 0)
            {
                _pendingEvents.Enqueue(new PendingEvent
                {
                    Kind = WindowEventKind.MouseMoveRelative,
                    X = deltaX,
                    Y = deltaY,
                    TimestampSeconds = timestampSeconds
                });
            }

            WarpPointerToCaptureCenter();
            return;
        }

        EnqueueMouseMove(x, y, timestampSeconds);
    }

    private void HandleButton(X11.XButtonEvent buttonEvent, bool isDown)
    {
        double? timestampSeconds = GetTimestampSeconds(buttonEvent.Time, buttonEvent.SendEvent);
        if (buttonEvent.Button >= 4 && buttonEvent.Button <= 7)
        {
            if (isDown)
            {
                EnsureMousePosition(buttonEvent.X, buttonEvent.Y, timestampSeconds);
                _pendingEvents.Enqueue(new PendingEvent
                {
                    Kind = WindowEventKind.MouseWheel,
                    TimestampSeconds = timestampSeconds,
                    X = buttonEvent.Button switch
                    {
                        6 => -1.0f,
                        7 => 1.0f,
                        _ => 0.0f
                    },
                    Y = buttonEvent.Button switch
                    {
                        4 => 1.0f,
                        5 => -1.0f,
                        _ => 0.0f
                    }
                });
            }

            return;
        }

        if (!TryMapMouseButton(buttonEvent.Button, out MouseButton button))
        {
            return;
        }

        EnsureMousePosition(buttonEvent.X, buttonEvent.Y, timestampSeconds);
        _pendingEvents.Enqueue(new PendingEvent
        {
            Kind = WindowEventKind.MouseButton,
            Button = button,
            Flag = isDown,
            TimestampSeconds = timestampSeconds
        });
    }

    private void EnsureMousePosition(int x, int y, double? timestampSeconds)
    {
        if (!_cursorCaptured && !_hasMousePosition)
        {
            EnqueueMouseMove(x, y, timestampSeconds);
        }
    }

    private void EnqueueMouseMove(int x, int y, double? timestampSeconds)
    {
        _hasMousePosition = true;
        _pendingEvents.Enqueue(new PendingEvent
        {
            Kind = WindowEventKind.MouseMove,
            X = x,
            Y = y,
            TimestampSeconds = timestampSeconds
        });
    }

    private void EnterCursorCapture()
    {
        EnsureInvisibleCursor();
        _captureCenterX = _clientWidth / 2;
        _captureCenterY = _clientHeight / 2;

        int result = X11.XGrabPointer(
            _runtime.Display,
            _window,
            1,
            (nint)(X11.ButtonPressMask | X11.ButtonReleaseMask | X11.PointerMotionMask),
            X11.GrabModeAsync,
            X11.GrabModeAsync,
            _window,
            _invisibleCursor,
            X11.CurrentTime);

        if (result != X11.GrabSuccess)
        {
            throw new SalixBackendException(SR.CursorCaptureFailed(result));
        }

        _cursorCaptured = true;
        _warpingPointer = false;
        WarpPointerToCaptureCenter();
    }

    private void ExitCursorCapture(bool recenter)
    {
        if (!_cursorCaptured)
        {
            return;
        }

        if (recenter)
        {
            WarpPointerToCaptureCenter();
        }

        _cursorCaptured = false;
        _warpingPointer = false;
        X11.XUngrabPointer(_runtime.Display, X11.CurrentTime);
        X11.XUndefineCursor(_runtime.Display, _window);
        if (_invisibleCursor != 0)
        {
            X11.XFreeCursor(_runtime.Display, _invisibleCursor);
            _invisibleCursor = 0;
        }

        if (recenter)
        {
            EnqueueMouseMove(_captureCenterX, _captureCenterY, null);
        }
        else if (X11.XQueryPointer(_runtime.Display, _window, out _, out _, out _, out _, out int x, out int y, out _) != 0)
        {
            EnqueueMouseMove(x, y, null);
        }

        X11.XFlush(_runtime.Display);
    }

    private void WarpPointerToCaptureCenter()
    {
        _warpingPointer = true;
        X11.XWarpPointer(_runtime.Display, None, _window, 0, 0, 0, 0, _captureCenterX, _captureCenterY);
        X11.XFlush(_runtime.Display);
    }

    private void EnsureInvisibleCursor()
    {
        if (_invisibleCursor != 0)
        {
            return;
        }

        byte* bitmapData = stackalloc byte[1];
        bitmapData[0] = 0;
        nint bitmap = X11.XCreateBitmapFromData(_runtime.Display, _window, bitmapData, 1, 1);
        if (bitmap == 0)
        {
            throw new SalixBackendException(SR.CursorCreationFailed);
        }

        X11.XColor foreground = default;
        X11.XColor background = default;
        _invisibleCursor = X11.XCreatePixmapCursor(
            _runtime.Display,
            bitmap,
            bitmap,
            ref foreground,
            ref background,
            0,
            0);
        X11.XFreePixmap(_runtime.Display, bitmap);

        if (_invisibleCursor == 0)
        {
            throw new SalixBackendException(SR.CursorCreationFailed);
        }

        X11.XDefineCursor(_runtime.Display, _window, _invisibleCursor);
    }

    private void SetNativeTitle()
    {
        nint title = System.Runtime.InteropServices.Marshal.StringToCoTaskMemUTF8(_title);
        try
        {
            X11.XStoreName(_runtime.Display, _window, title);
        }
        finally
        {
            System.Runtime.InteropServices.Marshal.FreeCoTaskMem(title);
        }

        nint utf8String = X11.XInternAtom(_runtime.Display, "UTF8_STRING", 0);
        nint netWmName = X11.XInternAtom(_runtime.Display, "_NET_WM_NAME", 0);
        byte[] bytes = Encoding.UTF8.GetBytes(_title);
        fixed (byte* data = bytes)
        {
            X11.XChangeProperty(_runtime.Display, _window, netWmName, utf8String, 8, 0, (nint)data, bytes.Length);
        }
    }

    private void SetResizeHints()
    {
        if (_resizable)
        {
            return;
        }

        X11.XSizeHints hints = new()
        {
            Flags = MinimumSizeHint | MaximumSizeHint,
            MinimumWidth = _clientWidth,
            MinimumHeight = _clientHeight,
            MaximumWidth = _clientWidth,
            MaximumHeight = _clientHeight
        };
        X11.XSetWMNormalHints(_runtime.Display, _window, ref hints);
    }

    private nint GetInputFocus()
    {
        return X11.XGetInputFocus(_runtime.Display, out nint focus, out _) == X11.Success ? focus : 0;
    }

    private bool IsAutoRepeatRelease(X11.XKeyEvent keyEvent)
    {
        if (X11.XPending(_runtime.Display) <= 0)
        {
            return false;
        }

        X11.XEvent next = default;
        X11.XPeekEvent(_runtime.Display, &next);
        return next.Type == X11.KeyPress
            && next.KeyEvent.KeyCode == keyEvent.KeyCode
            && next.KeyEvent.Time == keyEvent.Time;
    }

    private void DispatchPendingEvents(IPlatformEventSink eventSink)
    {
        while (_pendingEvents.Count > 0)
        {
            PendingEvent pending = _pendingEvents.Dequeue();
            switch (pending.Kind)
            {
            case WindowEventKind.Resized:
                eventSink.OnWindowResized(pending.IntA, pending.IntB);
                break;
            case WindowEventKind.FocusChanged:
                eventSink.OnWindowFocusChanged(pending.Flag);
                break;
            case WindowEventKind.Minimized:
                eventSink.OnWindowMinimized(pending.Flag);
                break;
            case WindowEventKind.Closing:
                eventSink.OnWindowClosing();
                break;
            case WindowEventKind.Key:
                eventSink.OnKeyEvent(pending.Key, pending.Flag, pending.IsRepeat, pending.TimestampSeconds);
                break;
            case WindowEventKind.Text:
                eventSink.OnTextInput(pending.CodePoint, pending.TimestampSeconds);
                break;
            case WindowEventKind.MouseMove:
                eventSink.OnMouseMove(pending.X, pending.Y, pending.TimestampSeconds);
                break;
            case WindowEventKind.MouseMoveRelative:
                eventSink.OnMouseMoveRelative(pending.X, pending.Y, pending.TimestampSeconds);
                break;
            case WindowEventKind.MouseButton:
                eventSink.OnMouseButton(pending.Button, pending.Flag, pending.TimestampSeconds);
                break;
            case WindowEventKind.MouseWheel:
                eventSink.OnMouseWheel(pending.X, pending.Y, pending.TimestampSeconds);
                break;
            }
        }
    }

    private static bool TryMapMouseButton(int button, out MouseButton mapped)
    {
        mapped = button switch
        {
            1 => MouseButton.Left,
            2 => MouseButton.Middle,
            3 => MouseButton.Right,
            8 => MouseButton.Extra1,
            9 => MouseButton.Extra2,
            _ => default
        };
        return button is >= 1 and <= 3 or 8 or 9;
    }

    private enum WindowEventKind
    {
        Resized,
        FocusChanged,
        Minimized,
        Closing,
        Key,
        Text,
        MouseMove,
        MouseMoveRelative,
        MouseButton,
        MouseWheel
    }

    private struct PendingEvent
    {
        public WindowEventKind Kind;
        public int IntA;
        public int IntB;
        public bool Flag;
        public bool IsRepeat;
        public uint CodePoint;
        public KeyCode Key;
        public MouseButton Button;
        public float X;
        public float Y;
        public double? TimestampSeconds;
    }
}
