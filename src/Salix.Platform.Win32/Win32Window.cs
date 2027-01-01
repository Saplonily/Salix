using System.Diagnostics;
using System.Runtime.InteropServices;
using static Salix.Platform.Win32.Win32NativeMethods;

namespace Salix.Platform.Win32;

/// <summary>Win32 window: maps native messages to <see cref="IPlatformEventSink"/> callbacks and owns the window's OpenGL context provider.</summary>
internal sealed class Win32Window : IPlatformWindow
{
    private readonly nint _instance;
    private readonly nint _windowHandle;
    private readonly nint _deviceContext;
    private readonly uint _style;
    private readonly bool _highDpi;
    private readonly GCHandle _selfHandle;
    private readonly Win32OpenGLContext _openGlContext;
    // MSG.time includes time spent asleep, unlike Environment.TickCount64 on .NET 10 for Windows.
    private readonly double _tickOriginSeconds =
        Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency - Win32NativeMethods.GetTickCount64() / 1000.0;

    private IPlatformEventSink? _eventSink;
    private MSG _queuedMessage;
    private WINDOWPLACEMENT _windowedPlacement;
    private string _title;
    private WindowMode? _pendingMode;
    private (int Width, int Height)? _pendingSize;
    private bool _resizedBeforePump;
    private char? _pendingHighSurrogate;
    private uint _pressedMouseButtons;
    private bool _cursorCaptured;
    private bool _isFocused;
    private bool _isMinimized;
    private bool _isClosing;
    private bool _disposed;

    internal Win32Window(nint instanceHandle, string className, WindowOptions options)
    {
        _instance = instanceHandle;
        _highDpi = options.HighDpi;
        _title = options.Title;

        uint style = WS_OVERLAPPEDWINDOW;
        if (!options.Resizable)
        {
            style &= ~(WS_THICKFRAME | WS_MAXIMIZEBOX);
        }

        _style = style;

        uint dpi = _highDpi ? Win32NativeMethods.GetSystemDpi() : DefaultDpi;
        (int outerWidth, int outerHeight) = ComputeOuterSize(options.Width, options.Height, dpi);

        _windowHandle = Win32NativeMethods.CreateWindowExW(
            0,
            className,
            options.Title,
            style,
            CW_USEDEFAULT,
            CW_USEDEFAULT,
            outerWidth,
            outerHeight,
            0,
            0,
            instanceHandle,
            0);

        if (_windowHandle == 0)
        {
            throw new SalixBackendException(SR.WindowCreationFailed(Marshal.GetLastWin32Error()));
        }

        _selfHandle = GCHandle.Alloc(this);
        Win32NativeMethods.SetWindowLongPtrW(_windowHandle, GWLP_USERDATA, GCHandle.ToIntPtr(_selfHandle));

        // The DC of a CS_OWNDC window is released on window destruction, so it is acquired once and never needs ReleaseDC.
        _deviceContext = Win32NativeMethods.GetDC(_windowHandle);

        _openGlContext = new Win32OpenGLContext(_deviceContext, _instance, className);

        // Before creation only the system DPI is known; if the window lands on a monitor with a different DPI, the client area is corrected afterwards.
        if (_highDpi)
        {
            uint actualDpi = Win32NativeMethods.GetDpiForWindowOrDefault(_windowHandle);
            if (actualDpi != dpi)
            {
                ResizeClientArea(options.Width, options.Height, actualDpi);
            }
        }

        TrySetMode(options.Mode);
        _resizedBeforePump = false;
    }

    public NativeWindowHandle NativeHandle => new(NativePlatformKind.Win32, _windowHandle, _instance);

    public int ClientWidth
        => Win32NativeMethods.GetClientRect(_windowHandle, out RECT rect) != 0 ? rect.Right - rect.Left : 0;

    public int ClientHeight
        => Win32NativeMethods.GetClientRect(_windowHandle, out RECT rect) != 0 ? rect.Bottom - rect.Top : 0;

    public float DpiScale => Win32NativeMethods.GetDpiForWindowOrDefault(_windowHandle) / (float)DefaultDpi;

    public bool IsFocused => _isFocused;

    public bool IsCursorCaptured => _cursorCaptured;

    public bool IsMinimized => _isMinimized;

    public bool IsClosing => _isClosing;

    public string Title
    {
        get => _title;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (Win32NativeMethods.SetWindowTextW(_windowHandle, value) == 0)
            {
                throw new SalixBackendException(SR.SetTitleFailed(Marshal.GetLastWin32Error()));
            }

            _title = value;
        }
    }

    public WindowMode Mode { get; private set; }

    public bool CanChangeMode => true;

    public bool TrySetMode(WindowMode mode)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!Enum.IsDefined(mode)) throw new ArgumentOutOfRangeException(nameof(mode));
        if (mode == Mode)
        {
            _pendingMode = null;
            return true;
        }
        if (IsMinimized) return false;

        // Once frames are running, keep client dimensions and the backbuffer in sync through Present.
        if (_eventSink is null) return ApplyMode(mode);
        _pendingMode = mode;
        return true;
    }

    private bool ApplyMode(WindowMode mode)
    {
        const uint flags = SWP_FRAMECHANGED | SWP_NOACTIVATE | SWP_NOZORDER;
        uint style = (uint)Win32NativeMethods.GetWindowLongPtrW(_windowHandle, GWL_STYLE);
        if (mode == WindowMode.BorderlessFullscreen)
        {
            nint monitor = Win32NativeMethods.MonitorFromWindow(_windowHandle, MONITOR_DEFAULTTONEAREST);
            MONITORINFO info = new() { Size = (uint)Marshal.SizeOf<MONITORINFO>() };
            _windowedPlacement.Length = (uint)Marshal.SizeOf<WINDOWPLACEMENT>();
            if (Win32NativeMethods.GetMonitorInfoW(monitor, ref info) == 0 ||
                Win32NativeMethods.GetWindowPlacement(_windowHandle, ref _windowedPlacement) == 0)
            {
                return false;
            }

            RECT bounds = info.Monitor;
            uint fullscreenStyle = (style & ~WS_OVERLAPPEDWINDOW) | WS_POPUP;
            if (!TrySetStyle(fullscreenStyle)) return false;
            if (Win32NativeMethods.SetWindowPos(_windowHandle, 0, bounds.Left, bounds.Top,
                bounds.Right - bounds.Left, bounds.Bottom - bounds.Top, flags) == 0)
            {
                TrySetStyle(style);
                return false;
            }
        }
        else
        {
            if (!TrySetStyle((style & ~WS_POPUP) | _style)) return false;
            WINDOWPLACEMENT placement = _windowedPlacement;
            // GetWindowPlacement reports a normal show command even for a hidden window.
            if ((style & WS_VISIBLE) == 0) placement.ShowCommand = 0;
            if (Win32NativeMethods.SetWindowPlacement(_windowHandle, placement) == 0)
            {
                TrySetStyle(style);
                return false;
            }
            Win32NativeMethods.SetWindowPos(_windowHandle, 0, 0, 0, 0, 0, flags | SWP_NOMOVE | SWP_NOSIZE);
        }

        Mode = mode;
        return true;
    }

    private bool TrySetStyle(uint style)
        => Win32NativeMethods.SetWindowLongPtrW(_windowHandle, GWL_STYLE, (nint)style) != 0 || Marshal.GetLastWin32Error() == 0;

    public void SetCursorCaptured(bool captured)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (captured == _cursorCaptured)
        {
            return;
        }

        if (captured)
        {
            // Capturing an unfocused window would hide and confine the cursor for a window the user is not working in.
            if (!_isFocused)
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
        if (Mode != WindowMode.Windowed) return;

        if (_eventSink is null)
        {
            ResizeClientArea(width, height, WindowDpi);
        }
        else
        {
            _pendingSize = (width, height);
        }
    }

    public void Show()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        Win32NativeMethods.ShowWindow(_windowHandle, SW_SHOW);
        Win32NativeMethods.SetForegroundWindow(_windowHandle);
    }

    public TFeature? GetFeature<TFeature>() where TFeature : class
    {
        return _openGlContext as TFeature;
    }

    internal void BeginPump(IPlatformEventSink eventSink)
    {
        _eventSink = eventSink;
        if (_resizedBeforePump)
        {
            _resizedBeforePump = false;
            eventSink.OnWindowResized(ClientWidth, ClientHeight);
        }
        if (_pendingSize is (int width, int height))
        {
            _pendingSize = null;
            ResizeClientArea(width, height, WindowDpi);
        }
        if (_pendingMode is WindowMode mode)
        {
            _pendingMode = null;
            ApplyMode(mode);
        }
    }

    internal void DispatchMessage(ref MSG message)
    {
        _queuedMessage = message;
        try
        {
            Win32NativeMethods.DispatchMessageW(ref message);
        }
        finally
        {
            _queuedMessage = default;
        }
    }

    /// <summary>Handles a native message received by this window and returns the window procedure result.</summary>
    internal nint HandleMessage(nint windowHandle, uint message, nint wParam, nint lParam)
    {
        if (_disposed)
        {
            return Win32NativeMethods.DefWindowProcW(windowHandle, message, wParam, lParam);
        }

        // Consume the queued timestamp once; synchronous and reentrant messages must not inherit it.
        double? timestampSeconds = null;
        if (_queuedMessage.WindowHandle == windowHandle && _queuedMessage.Message == message
            && _queuedMessage.WParam == wParam && _queuedMessage.LParam == lParam)
        {
            long now = (long)Win32NativeMethods.GetTickCount64();
            int delta = unchecked((int)(_queuedMessage.Time - (uint)now));
            timestampSeconds = _tickOriginSeconds + (now + delta) / 1000.0;
            _queuedMessage = default;
        }

        switch (message)
        {
        case WM_SIZE:
        {
            int width = LowWord(lParam);
            int height = HighWord(lParam);

            if ((int)wParam == SIZE_MINIMIZED)
            {
                _isMinimized = true;
                _eventSink?.OnWindowMinimized(true);
            }
            else
            {
                _isMinimized = false;
                if (width > 0 && height > 0)
                {
                    if (_cursorCaptured)
                    {
                        ClipCursorToClient();
                    }

                    _resizedBeforePump = _eventSink is null;
                    _eventSink?.OnWindowResized(width, height);
                }
            }

            return 0;
        }

        case WM_CLOSE:
            _isClosing = true;
            _eventSink?.OnWindowClosing();
            return 0;

        case WM_SETFOCUS:
            _isFocused = true;
            _eventSink?.OnWindowFocusChanged(true);
            return 0;

        case WM_KILLFOCUS:
            _isFocused = false;

            // Capture is tied to focus: release it before the application sees the focus change so the cursor is
            // usable again and no further relative motion is produced for an unfocused window.
            if (_cursorCaptured)
            {
                ExitCursorCapture(recenter: false);
            }

            if (_pressedMouseButtons != 0)
            {
                _pressedMouseButtons = 0;
                Win32NativeMethods.ReleaseCapture();
            }

            _eventSink?.OnWindowFocusChanged(false);
            return 0;

        case WM_CAPTURECHANGED:
            // ReleaseCapture also sends this synchronously, after we have cleared the mask.
            while (_pressedMouseButtons != 0)
            {
                int bit = System.Numerics.BitOperations.TrailingZeroCount(_pressedMouseButtons);
                _pressedMouseButtons &= _pressedMouseButtons - 1;
                _eventSink?.OnMouseButtonCancel((MouseButton)bit, timestampSeconds);
            }
            return 0;

        case WM_SETCURSOR:
            if (_cursorCaptured && LowWord(lParam) == HTCLIENT)
            {
                Win32NativeMethods.SetCursor(0);
                return 1;
            }

            break;

        case WM_INPUT:
            if (_cursorCaptured)
            {
                HandleRawInput(lParam, timestampSeconds);
            }

            // WM_INPUT must still reach DefWindowProc so the system can clean up the raw input buffer.
            break;

        case WM_KEYDOWN:
            DispatchKeyEvent((uint)(long)wParam, true, lParam, timestampSeconds);
            return 0;

        // System keys must still reach DefWindowProc, otherwise shortcuts such as Alt+F4 and Alt+Space stop working.
        case WM_SYSKEYDOWN:
            DispatchKeyEvent((uint)(long)wParam, true, lParam, timestampSeconds);
            break;

        case WM_KEYUP:
            DispatchKeyEvent((uint)(long)wParam, false, lParam, timestampSeconds);
            return 0;

        case WM_SYSKEYUP:
            DispatchKeyEvent((uint)(long)wParam, false, lParam, timestampSeconds);
            break;

        case WM_CHAR:
            DispatchTextInput((char)((long)wParam & 0xFFFF), timestampSeconds);
            return 0;

        case WM_SYSCHAR:
            return 0;

        case WM_MOUSEMOVE:
            // While captured, relative motion is the only mouse motion the application sees; absolute client
            // coordinates would stop at the window edge and would make MouseDelta jump when capture ends.
            if (_cursorCaptured)
            {
                return 0;
            }

            _eventSink?.OnMouseMove(ExtractMouseX(lParam), ExtractMouseY(lParam), timestampSeconds);
            return 0;

        case WM_LBUTTONDOWN:
            return DispatchMouseButton(MouseButton.Left, true, lParam, timestampSeconds);
        case WM_LBUTTONUP:
            return DispatchMouseButton(MouseButton.Left, false, lParam, timestampSeconds);
        case WM_RBUTTONDOWN:
            return DispatchMouseButton(MouseButton.Right, true, lParam, timestampSeconds);
        case WM_RBUTTONUP:
            return DispatchMouseButton(MouseButton.Right, false, lParam, timestampSeconds);
        case WM_MBUTTONDOWN:
            return DispatchMouseButton(MouseButton.Middle, true, lParam, timestampSeconds);
        case WM_MBUTTONUP:
            return DispatchMouseButton(MouseButton.Middle, false, lParam, timestampSeconds);

        case WM_XBUTTONDOWN:
            DispatchMouseButton(ExtractExtraButton(wParam), true, lParam, timestampSeconds);
            return 1;
        case WM_XBUTTONUP:
            DispatchMouseButton(ExtractExtraButton(wParam), false, lParam, timestampSeconds);
            return 1;

        case WM_MOUSEWHEEL:
            _eventSink?.OnMouseWheel(0.0f, (short)HighWord(wParam) / (float)WHEEL_DELTA, timestampSeconds);
            return 0;
        }

        return Win32NativeMethods.DefWindowProcW(windowHandle, message, wParam, lParam);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        // DestroyWindow sends WM_KILLFOCUS, but the window procedure stops handling messages once disposed is set,
        // so the global cursor clip must be released first.
        if (_cursorCaptured)
        {
            ExitCursorCapture(recenter: false);
        }

        _disposed = true;
        _eventSink = null;

        _openGlContext.Dispose();

        if (_windowHandle != 0)
        {
            Win32NativeMethods.DestroyWindow(_windowHandle);
        }

        if (_selfHandle.IsAllocated)
        {
            _selfHandle.Free();
        }
    }

    private uint WindowDpi => _highDpi ? Win32NativeMethods.GetDpiForWindowOrDefault(_windowHandle) : DefaultDpi;

    private void ResizeClientArea(int width, int height, uint dpi)
    {
        (int outerWidth, int outerHeight) = ComputeOuterSize(width, height, dpi);
        Win32NativeMethods.SetWindowPos(_windowHandle, 0, 0, 0, outerWidth, outerHeight, SWP_NOMOVE | SWP_NOZORDER);
    }

    private (int Width, int Height) ComputeOuterSize(int width, int height, uint dpi)
    {
        RECT rect = new() { Right = width, Bottom = height };
        AdjustClientRect(ref rect, dpi);
        return (rect.Right - rect.Left, rect.Bottom - rect.Top);
    }

    private void AdjustClientRect(ref RECT rect, uint dpi)
    {
        if (_highDpi)
        {
            Win32NativeMethods.AdjustWindowRectForDpi(ref rect, _style, 0, dpi);
        }
        else
        {
            Win32NativeMethods.AdjustWindowRectEx(ref rect, _style, 0, 0);
        }
    }

    private void DispatchKeyEvent(uint virtualKey, bool isDown, nint lParam, double? timestampSeconds)
    {
        KeyCode key = Win32KeyMap.Map(virtualKey);
        if (key == KeyCode.Unknown)
        {
            return;
        }

        _eventSink?.OnKeyEvent(key, isDown, ((long)lParam & KeyRepeatFlag) != 0, timestampSeconds);
    }

    private void DispatchTextInput(char character, double? timestampSeconds)
    {
        if (char.IsHighSurrogate(character))
        {
            _pendingHighSurrogate = character;
            return;
        }

        if (char.IsLowSurrogate(character))
        {
            if (_pendingHighSurrogate is not char highSurrogate)
            {
                return;
            }

            _pendingHighSurrogate = null;
            uint codePoint = (uint)(0x10000 + ((highSurrogate - 0xD800) << 10) + (character - 0xDC00));
            _eventSink?.OnTextInput(codePoint, timestampSeconds);
            return;
        }

        _pendingHighSurrogate = null;
        _eventSink?.OnTextInput(character, timestampSeconds);
    }

    private nint DispatchMouseButton(MouseButton button, bool isDown, nint lParam, double? timestampSeconds)
    {
        if (!_cursorCaptured)
        {
            // A click can arrive right after a focus change without a preceding WM_MOUSEMOVE; the button message
            // carries the client position, so menus hit-test against where the click actually happened.
            _eventSink?.OnMouseMove(ExtractMouseX(lParam), ExtractMouseY(lParam), timestampSeconds);
        }

        uint mask = 1u << (int)button;

        if (isDown)
        {
            if (_pressedMouseButtons == 0)
            {
                Win32NativeMethods.SetCapture(_windowHandle);
            }

            _pressedMouseButtons |= mask;
        }
        else
        {
            _pressedMouseButtons &= ~mask;
            if (_pressedMouseButtons == 0)
            {
                Win32NativeMethods.ReleaseCapture();
            }
        }

        _eventSink?.OnMouseButton(button, isDown, timestampSeconds);
        return 0;
    }

    private void EnterCursorCapture()
    {
        if (!TryGetClientCenter(out _, out POINT screenCenter))
        {
            throw new SalixBackendException(SR.CursorCaptureFailed(Marshal.GetLastWin32Error()));
        }

        Win32NativeMethods.SetCursorPos(screenCenter.X, screenCenter.Y);

        RAWINPUTDEVICE device = new()
        {
            UsagePage = HID_USAGE_PAGE_GENERIC,
            Usage = HID_USAGE_GENERIC_MOUSE,
            Flags = 0,
            Target = _windowHandle
        };

        if (Win32NativeMethods.RegisterRawInputDevices(ref device, 1, (uint)Marshal.SizeOf<RAWINPUTDEVICE>()) == 0)
        {
            throw new SalixBackendException(SR.CursorCaptureFailed(Marshal.GetLastWin32Error()));
        }

        _cursorCaptured = true;
        ClipCursorToClient();
        Win32NativeMethods.SetCursor(0);
    }

    private void ExitCursorCapture(bool recenter)
    {
        _cursorCaptured = false;

        RAWINPUTDEVICE device = new()
        {
            UsagePage = HID_USAGE_PAGE_GENERIC,
            Usage = HID_USAGE_GENERIC_MOUSE,
            Flags = RIDEV_REMOVE,
            Target = 0
        };
        Win32NativeMethods.RegisterRawInputDevices(ref device, 1, (uint)Marshal.SizeOf<RAWINPUTDEVICE>());

        Win32NativeMethods.ClipCursor((nint)0);
        Win32NativeMethods.SetCursor(Win32NativeMethods.LoadCursorW(0, IDC_ARROW));

        if (recenter && TryGetClientCenter(out POINT clientCenter, out POINT screenCenter))
        {
            Win32NativeMethods.SetCursorPos(screenCenter.X, screenCenter.Y);
            _eventSink?.OnMouseMove(clientCenter.X, clientCenter.Y);
            return;
        }

        // Report where the real cursor is now so the absolute position used by menus is correct immediately,
        // without waiting for the next WM_MOUSEMOVE. Input treats this as the end of relative mode.
        if (Win32NativeMethods.GetCursorPos(out POINT point) != 0
            && Win32NativeMethods.ScreenToClient(_windowHandle, ref point) != 0)
        {
            _eventSink?.OnMouseMove(point.X, point.Y);
        }
    }

    private void ClipCursorToClient()
    {
        if (Win32NativeMethods.GetClientRect(_windowHandle, out RECT client) == 0)
        {
            return;
        }

        POINT topLeft = default;
        POINT bottomRight = new() { X = client.Right, Y = client.Bottom };
        if (Win32NativeMethods.ClientToScreen(_windowHandle, ref topLeft) == 0
            || Win32NativeMethods.ClientToScreen(_windowHandle, ref bottomRight) == 0)
        {
            return;
        }

        RECT clip = new() { Left = topLeft.X, Top = topLeft.Y, Right = bottomRight.X, Bottom = bottomRight.Y };
        Win32NativeMethods.ClipCursor(ref clip);
    }

    private bool TryGetClientCenter(out POINT clientCenter, out POINT screenCenter)
    {
        clientCenter = default;
        screenCenter = default;
        if (Win32NativeMethods.GetClientRect(_windowHandle, out RECT client) == 0)
        {
            return false;
        }

        clientCenter.X = (client.Left + client.Right) / 2;
        clientCenter.Y = (client.Top + client.Bottom) / 2;
        screenCenter = clientCenter;
        return Win32NativeMethods.ClientToScreen(_windowHandle, ref screenCenter) != 0;
    }

    private unsafe void HandleRawInput(nint rawInputHandle, double? timestampSeconds)
    {
        RAWINPUT raw = default;
        uint size = (uint)sizeof(RAWINPUT);
        uint headerSize = (uint)sizeof(RAWINPUTHEADER);

        if (Win32NativeMethods.GetRawInputData(rawInputHandle, RID_INPUT, (nint)(&raw), ref size, headerSize) != size)
        {
            return;
        }

        if (raw.Header.Type != RIM_TYPEMOUSE || (raw.Mouse.Flags & MOUSE_MOVE_ABSOLUTE) != 0)
        {
            // Absolute raw devices (remote desktop, tablets) do not describe relative motion.
            return;
        }

        if (raw.Mouse.LastX != 0 || raw.Mouse.LastY != 0)
        {
            _eventSink?.OnMouseMoveRelative(raw.Mouse.LastX, raw.Mouse.LastY, timestampSeconds);
            if (TryGetClientCenter(out _, out POINT screenCenter))
            {
                Win32NativeMethods.SetCursorPos(screenCenter.X, screenCenter.Y);
            }
        }
    }

    private static MouseButton ExtractExtraButton(nint wParam)
        => HighWord(wParam) == XBUTTON1 ? MouseButton.Extra1 : MouseButton.Extra2;

    private static int LowWord(nint value) => (int)((long)value & 0xFFFF);

    private static int HighWord(nint value) => (int)(((long)value >> 16) & 0xFFFF);

    private static float ExtractMouseX(nint lParam) => (short)LowWord(lParam);

    private static float ExtractMouseY(nint lParam) => (short)HighWord(lParam);
}
