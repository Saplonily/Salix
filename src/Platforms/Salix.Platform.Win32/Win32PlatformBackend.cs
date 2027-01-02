using System.Runtime.InteropServices;
using static Salix.Platform.Win32.Win32NativeMethods;

namespace Salix.Platform.Win32;

/// <summary>Win32 platform backend: registers the window class, creates windows, pumps messages, and provides WGL contexts.</summary>
public sealed class Win32PlatformBackend : IPlatformBackend
{
    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate nint WindowProcedure(nint windowHandle, uint message, nint wParam, nint lParam);

    // The window procedure delegate must stay referenced by a static field; otherwise the marshalling stub is collected and native code calls an invalid address.
    private static readonly WindowProcedure _windowProcedure = HandleNativeMessage;
    private static readonly nint _windowProcedurePointer = Marshal.GetFunctionPointerForDelegate(_windowProcedure);

    private readonly string _className = $"SalixWin32Window_{Guid.NewGuid():N}";

    private nint _instance;
    private nint _classNamePointer;
    private ushort _classAtom;
    private Win32Window? _window;
    private bool _initialized;
    private bool _disposed;

    public string Name => "Win32";

    public void Initialize()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (_initialized)
        {
            return;
        }

        Win32NativeMethods.EnableDpiAwareness();

        _instance = Win32NativeMethods.GetModuleHandleW(null);
        if (_instance == 0)
        {
            throw new SalixBackendException(SR.ModuleHandleFailed(Marshal.GetLastWin32Error()));
        }

        // The class name lives in unmanaged memory so its address stays valid between registration and unregistration.
        _classNamePointer = Marshal.StringToHGlobalUni(_className);

        WNDCLASSEXW windowClass = new()
        {
            Size = (uint)Marshal.SizeOf<WNDCLASSEXW>(),
            Style = CS_OWNDC | CS_HREDRAW | CS_VREDRAW,
            WindowProc = _windowProcedurePointer,
            Instance = _instance,
            Cursor = Win32NativeMethods.LoadCursorW(0, IDC_ARROW),
            ClassName = _classNamePointer
        };

        _classAtom = Win32NativeMethods.RegisterClassExW(ref windowClass);
        if (_classAtom == 0)
        {
            Marshal.FreeHGlobal(_classNamePointer);
            _classNamePointer = 0;
            throw new SalixBackendException(SR.WindowClassRegistrationFailed(Marshal.GetLastWin32Error()));
        }

        _initialized = true;
    }

    public IPlatformWindow CreateWindow(in WindowOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (!_initialized)
        {
            throw new InvalidOperationException(SR.InitializeRequired);
        }

        if (_window is not null)
        {
            throw new InvalidOperationException(SR.SingleWindowOnly);
        }

        _window = new Win32Window(_instance, _className, options);
        return _window;
    }

    public void PumpEvents(IPlatformEventSink eventSink)
    {
        ArgumentNullException.ThrowIfNull(eventSink);
        ObjectDisposedException.ThrowIf(_disposed, this);

        Win32Window? window = _window;
        if (window is null)
        {
            return;
        }

        window.BeginPump(eventSink);

        MSG message = default;
        while (Win32NativeMethods.PeekMessageW(ref message, 0, 0, 0, PM_REMOVE) != 0)
        {
            Win32NativeMethods.TranslateMessage(ref message);
            window.DispatchMessage(ref message);
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        _window?.Dispose();
        _window = null;

        if (_classAtom != 0)
        {
            Win32NativeMethods.UnregisterClassW(_className, _instance);
            _classAtom = 0;
        }

        if (_classNamePointer != 0)
        {
            Marshal.FreeHGlobal(_classNamePointer);
            _classNamePointer = 0;
        }

        _initialized = false;
    }

    private static nint HandleNativeMessage(nint windowHandle, uint message, nint wParam, nint lParam)
    {
        nint userData = Win32NativeMethods.GetWindowLongPtrW(windowHandle, GWLP_USERDATA);
        if (userData != 0 && GCHandle.FromIntPtr(userData).Target is Win32Window window)
        {
            return window.HandleMessage(windowHandle, message, wParam, lParam);
        }

        return Win32NativeMethods.DefWindowProcW(windowHandle, message, wParam, lParam);
    }
}
