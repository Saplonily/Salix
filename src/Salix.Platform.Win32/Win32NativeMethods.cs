using System.Runtime.InteropServices;

namespace Salix.Platform.Win32;

/// <summary>Constants, structures, and native function declarations used by the Win32 platform.</summary>
internal static unsafe partial class Win32NativeMethods
{
    /// <summary>DPI value that corresponds to 100% scaling.</summary>
    internal const uint DefaultDpi = 96;

    /// <summary><c>DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2</c>.</summary>
    private const int PerMonitorAwareV2DpiContext = -4;

    /// <summary><c>PROCESS_PER_MONITOR_DPI_AWARE</c>.</summary>
    private const int PerMonitorDpiAware = 2;

    internal const uint CS_VREDRAW = 0x0001;
    internal const uint CS_HREDRAW = 0x0002;
    internal const uint CS_OWNDC = 0x0020;

    internal const uint WS_OVERLAPPEDWINDOW = 0x00CF0000;
    internal const uint WS_THICKFRAME = 0x00040000;
    internal const uint WS_MAXIMIZEBOX = 0x00010000;
    internal const uint WS_POPUP = 0x80000000;

    internal const uint WS_VISIBLE = 0x10000000;
    internal const int GWL_STYLE = -16;
    internal const uint MONITOR_DEFAULTTONEAREST = 2;

    internal const uint SWP_NOSIZE = 0x0001;
    internal const uint SWP_NOMOVE = 0x0002;
    internal const uint SWP_NOZORDER = 0x0004;
    internal const uint SWP_NOACTIVATE = 0x0010;
    internal const uint SWP_FRAMECHANGED = 0x0020;

    internal const int SW_SHOW = 5;
    internal const uint PM_REMOVE = 0x0001;
    internal const int GWLP_USERDATA = -21;
    internal const int SIZE_MINIMIZED = 1;
    internal const int IDC_ARROW = 32512;
    internal const int CW_USEDEFAULT = unchecked((int)0x80000000);

    internal const uint WM_SIZE = 0x0005;
    internal const uint WM_SETFOCUS = 0x0007;
    internal const uint WM_KILLFOCUS = 0x0008;
    internal const uint WM_CLOSE = 0x0010;
    internal const uint WM_SETCURSOR = 0x0020;
    internal const uint WM_INPUT = 0x00FF;
    internal const uint WM_CAPTURECHANGED = 0x0215;
    internal const uint WM_KEYDOWN = 0x0100;
    internal const uint WM_KEYUP = 0x0101;
    internal const uint WM_CHAR = 0x0102;
    internal const uint WM_SYSKEYDOWN = 0x0104;
    internal const uint WM_SYSKEYUP = 0x0105;
    internal const uint WM_SYSCHAR = 0x0106;
    internal const uint WM_MOUSEMOVE = 0x0200;
    internal const uint WM_LBUTTONDOWN = 0x0201;
    internal const uint WM_LBUTTONUP = 0x0202;
    internal const uint WM_RBUTTONDOWN = 0x0204;
    internal const uint WM_RBUTTONUP = 0x0205;
    internal const uint WM_MBUTTONDOWN = 0x0207;
    internal const uint WM_MBUTTONUP = 0x0208;
    internal const uint WM_MOUSEWHEEL = 0x020A;
    internal const uint WM_XBUTTONDOWN = 0x020B;
    internal const uint WM_XBUTTONUP = 0x020C;

    internal const int XBUTTON1 = 1;
    internal const int XBUTTON2 = 2;
    internal const uint WHEEL_DELTA = 120;

    internal const int HTCLIENT = 1;
    internal const uint RID_INPUT = 0x10000003;
    internal const uint RIDEV_REMOVE = 0x00000001;
    internal const uint RIM_TYPEMOUSE = 0;
    internal const ushort HID_USAGE_PAGE_GENERIC = 0x01;
    internal const ushort HID_USAGE_GENERIC_MOUSE = 0x02;
    internal const ushort MOUSE_MOVE_ABSOLUTE = 0x01;

    /// <summary>Bit in the <c>lParam</c> of key messages that marks auto-repeat.</summary>
    internal const long KeyRepeatFlag = 0x40000000L;

    internal const uint PFD_DOUBLEBUFFER = 0x00000001;
    internal const uint PFD_DRAW_TO_WINDOW = 0x00000004;
    internal const uint PFD_SUPPORT_OPENGL = 0x00000020;
    internal const byte PFD_TYPE_RGBA = 0;
    internal const byte PFD_MAIN_PLANE = 0;

    internal const int WGL_DRAW_TO_WINDOW_ARB = 0x2001;
    internal const int WGL_SUPPORT_OPENGL_ARB = 0x2010;
    internal const int WGL_DOUBLE_BUFFER_ARB = 0x2011;
    internal const int WGL_PIXEL_TYPE_ARB = 0x2013;
    internal const int WGL_COLOR_BITS_ARB = 0x2014;
    internal const int WGL_ALPHA_BITS_ARB = 0x201B;
    internal const int WGL_DEPTH_BITS_ARB = 0x2022;
    internal const int WGL_STENCIL_BITS_ARB = 0x2023;
    internal const int WGL_TYPE_RGBA_ARB = 0x202B;
    internal const int WGL_FRAMEBUFFER_SRGB_CAPABLE_ARB = 0x20A9;
    internal const int WGL_CONTEXT_MAJOR_VERSION_ARB = 0x2091;
    internal const int WGL_CONTEXT_MINOR_VERSION_ARB = 0x2092;
    internal const int WGL_CONTEXT_FLAGS_ARB = 0x2094;
    internal const int WGL_CONTEXT_PROFILE_MASK_ARB = 0x9126;
    internal const int WGL_CONTEXT_CORE_PROFILE_BIT_ARB = 0x00000001;
    internal const int WGL_CONTEXT_DEBUG_BIT_ARB = 0x00000001;

    private static readonly nint _user32Module = NativeLibrary.Load("user32.dll");

    // The entry points below are missing on older Windows versions; their pointers stay null and callers fall back.
    private static delegate* unmanaged<nint, uint> _getDpiForWindow;
    private static delegate* unmanaged<uint> _getDpiForSystem;
    private static delegate* unmanaged<RECT*, uint, int, uint, uint, int> _adjustWindowRectExForDpi;

    static Win32NativeMethods()
    {
        if (NativeLibrary.TryGetExport(_user32Module, "GetDpiForWindow", out nint getDpiForWindow))
        {
            _getDpiForWindow = (delegate* unmanaged<nint, uint>)getDpiForWindow;
        }

        if (NativeLibrary.TryGetExport(_user32Module, "GetDpiForSystem", out nint getDpiForSystem))
        {
            _getDpiForSystem = (delegate* unmanaged<uint>)getDpiForSystem;
        }

        if (NativeLibrary.TryGetExport(_user32Module, "AdjustWindowRectExForDpi", out nint adjustWindowRectExForDpi))
        {
            _adjustWindowRectExForDpi = (delegate* unmanaged<RECT*, uint, int, uint, uint, int>)adjustWindowRectExForDpi;
        }
    }

    /// <summary>Enables process DPI awareness following the documented fallback chain.</summary>
    internal static void EnableDpiAwareness()
    {
        if (NativeLibrary.TryGetExport(_user32Module, "SetProcessDpiAwarenessContext", out nint setContext))
        {
            var setDpiAwarenessContext = (delegate* unmanaged<nint, int>)setContext;
            if (setDpiAwarenessContext((nint)PerMonitorAwareV2DpiContext) != 0)
            {
                return;
            }
        }

        if (NativeLibrary.TryLoad("shcore.dll", out nint shcoreModule)
            && NativeLibrary.TryGetExport(shcoreModule, "SetProcessDpiAwareness", out nint setAwareness))
        {
            var setProcessDpiAwareness = (delegate* unmanaged<int, int>)setAwareness;
            if (setProcessDpiAwareness(PerMonitorDpiAware) == 0)
            {
                return;
            }
        }

        SetProcessDPIAware();
    }

    /// <summary>Returns the DPI of the monitor that hosts the window, or <see cref="DefaultDpi"/> when the entry point is missing or the window is invalid.</summary>
    internal static uint GetDpiForWindowOrDefault(nint windowHandle)
    {
        if (_getDpiForWindow != null)
        {
            uint dpi = _getDpiForWindow(windowHandle);
            if (dpi != 0)
            {
                return dpi;
            }
        }

        return DefaultDpi;
    }

    /// <summary>Returns the system DPI, or <see cref="DefaultDpi"/> when the entry point is missing.</summary>
    internal static uint GetSystemDpi()
    {
        if (_getDpiForSystem != null)
        {
            uint dpi = _getDpiForSystem();
            if (dpi != 0)
            {
                return dpi;
            }
        }

        return DefaultDpi;
    }

    /// <summary>Converts a client size into a window size for the given DPI, falling back to <c>AdjustWindowRectEx</c> when <c>AdjustWindowRectExForDpi</c> is unavailable.</summary>
    internal static void AdjustWindowRectForDpi(ref RECT rect, uint style, uint extendedStyle, uint dpi)
    {
        if (_adjustWindowRectExForDpi == null)
        {
            AdjustWindowRectEx(ref rect, style, 0, extendedStyle);
            return;
        }

        fixed (RECT* rectPointer = &rect)
        {
            _adjustWindowRectExForDpi(rectPointer, style, 0, extendedStyle, dpi);
        }
    }

    [LibraryImport("kernel32.dll")]
    internal static partial ulong GetTickCount64();

    [LibraryImport("kernel32.dll", EntryPoint = "GetModuleHandleW", StringMarshalling = StringMarshalling.Utf16, SetLastError = true)]
    internal static partial nint GetModuleHandleW(string? moduleName);

    [LibraryImport("user32.dll", EntryPoint = "RegisterClassExW", SetLastError = true)]
    internal static partial ushort RegisterClassExW(ref WNDCLASSEXW windowClass);

    [LibraryImport("user32.dll", EntryPoint = "UnregisterClassW", StringMarshalling = StringMarshalling.Utf16, SetLastError = true)]
    internal static partial int UnregisterClassW(string className, nint instanceHandle);

    [LibraryImport("user32.dll", EntryPoint = "CreateWindowExW", StringMarshalling = StringMarshalling.Utf16, SetLastError = true)]
    internal static partial nint CreateWindowExW(
        uint extendedStyle,
        string className,
        string windowName,
        uint style,
        int x,
        int y,
        int width,
        int height,
        nint parentHandle,
        nint menuHandle,
        nint instanceHandle,
        nint parameter);

    [LibraryImport("user32.dll", EntryPoint = "DefWindowProcW")]
    internal static partial nint DefWindowProcW(nint windowHandle, uint message, nint wParam, nint lParam);

    [LibraryImport("user32.dll", EntryPoint = "DestroyWindow", SetLastError = true)]
    internal static partial int DestroyWindow(nint windowHandle);

    [LibraryImport("user32.dll", EntryPoint = "ShowWindow")]
    internal static partial int ShowWindow(nint windowHandle, int command);

    [LibraryImport("user32.dll", EntryPoint = "SetForegroundWindow")]
    internal static partial int SetForegroundWindow(nint windowHandle);

    [LibraryImport("user32.dll", EntryPoint = "SetWindowTextW", StringMarshalling = StringMarshalling.Utf16, SetLastError = true)]
    internal static partial int SetWindowTextW(nint windowHandle, string text);

    [LibraryImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    internal static partial nint GetWindowLongPtrW(nint windowHandle, int index);

    [LibraryImport("user32.dll", EntryPoint = "SetWindowLongPtrW", SetLastError = true)]
    internal static partial nint SetWindowLongPtrW(nint windowHandle, int index, nint value);

    [LibraryImport("user32.dll", EntryPoint = "MonitorFromWindow")]
    internal static partial nint MonitorFromWindow(nint windowHandle, uint flags);

    [LibraryImport("user32.dll", EntryPoint = "GetMonitorInfoW", SetLastError = true)]
    internal static partial int GetMonitorInfoW(nint monitor, ref MONITORINFO info);

    [LibraryImport("user32.dll", EntryPoint = "GetWindowPlacement", SetLastError = true)]
    internal static partial int GetWindowPlacement(nint windowHandle, ref WINDOWPLACEMENT placement);

    [LibraryImport("user32.dll", EntryPoint = "SetWindowPlacement", SetLastError = true)]
    internal static partial int SetWindowPlacement(nint windowHandle, in WINDOWPLACEMENT placement);

    [LibraryImport("user32.dll", EntryPoint = "GetClientRect", SetLastError = true)]
    internal static partial int GetClientRect(nint windowHandle, out RECT rect);

    [LibraryImport("user32.dll", EntryPoint = "AdjustWindowRectEx", SetLastError = true)]
    internal static partial int AdjustWindowRectEx(ref RECT rect, uint style, int menu, uint extendedStyle);

    [LibraryImport("user32.dll", EntryPoint = "SetWindowPos", SetLastError = true)]
    internal static partial int SetWindowPos(nint windowHandle, nint insertAfter, int x, int y, int width, int height, uint flags);

    [LibraryImport("user32.dll", EntryPoint = "PeekMessageW")]
    internal static partial int PeekMessageW(ref MSG message, nint windowHandle, uint filterMin, uint filterMax, uint removeMessage);

    [LibraryImport("user32.dll", EntryPoint = "TranslateMessage")]
    internal static partial int TranslateMessage(ref MSG message);

    [LibraryImport("user32.dll", EntryPoint = "DispatchMessageW")]
    internal static partial nint DispatchMessageW(ref MSG message);

    [LibraryImport("user32.dll", EntryPoint = "LoadCursorW")]
    internal static partial nint LoadCursorW(nint instanceHandle, nint cursorName);

    [LibraryImport("user32.dll", EntryPoint = "SetCapture")]
    internal static partial nint SetCapture(nint windowHandle);

    [LibraryImport("user32.dll", EntryPoint = "ReleaseCapture")]
    internal static partial int ReleaseCapture();

    [LibraryImport("user32.dll", EntryPoint = "SetCursor")]
    internal static partial nint SetCursor(nint cursorHandle);

    [LibraryImport("user32.dll", EntryPoint = "ClipCursor")]
    internal static partial int ClipCursor(ref RECT rect);

    [LibraryImport("user32.dll", EntryPoint = "ClipCursor")]
    internal static partial int ClipCursor(nint rect);

    [LibraryImport("user32.dll", EntryPoint = "ClientToScreen", SetLastError = true)]
    internal static partial int ClientToScreen(nint windowHandle, ref POINT point);

    [LibraryImport("user32.dll", EntryPoint = "ScreenToClient", SetLastError = true)]
    internal static partial int ScreenToClient(nint windowHandle, ref POINT point);

    [LibraryImport("user32.dll", EntryPoint = "GetCursorPos", SetLastError = true)]
    internal static partial int GetCursorPos(out POINT point);

    [LibraryImport("user32.dll", EntryPoint = "SetCursorPos", SetLastError = true)]
    internal static partial int SetCursorPos(int x, int y);

    [LibraryImport("user32.dll", EntryPoint = "RegisterRawInputDevices", SetLastError = true)]
    internal static partial int RegisterRawInputDevices(ref RAWINPUTDEVICE devices, uint deviceCount, uint size);

    [LibraryImport("user32.dll", EntryPoint = "GetRawInputData")]
    internal static partial uint GetRawInputData(nint rawInputHandle, uint command, nint data, ref uint size, uint headerSize);

    [LibraryImport("user32.dll", EntryPoint = "GetDC", SetLastError = true)]
    internal static partial nint GetDC(nint windowHandle);

    [LibraryImport("user32.dll", EntryPoint = "SetProcessDPIAware", SetLastError = true)]
    internal static partial int SetProcessDPIAware();

    [LibraryImport("gdi32.dll", EntryPoint = "SwapBuffers")]
    internal static partial int SwapBuffers(nint deviceContext);

    [LibraryImport("gdi32.dll", EntryPoint = "ChoosePixelFormat", SetLastError = true)]
    internal static partial int ChoosePixelFormat(nint deviceContext, ref PIXELFORMATDESCRIPTOR format);

    [LibraryImport("gdi32.dll", EntryPoint = "SetPixelFormat", SetLastError = true)]
    internal static partial int SetPixelFormat(nint deviceContext, int format, ref PIXELFORMATDESCRIPTOR formatDescriptor);

    [LibraryImport("gdi32.dll", EntryPoint = "DescribePixelFormat", SetLastError = true)]
    internal static partial int DescribePixelFormat(nint deviceContext, int format, uint size, ref PIXELFORMATDESCRIPTOR formatDescriptor);

    [LibraryImport("opengl32.dll", EntryPoint = "wglCreateContext", SetLastError = true)]
    internal static partial nint wglCreateContext(nint deviceContext);

    [LibraryImport("opengl32.dll", EntryPoint = "wglDeleteContext")]
    internal static partial int wglDeleteContext(nint openGlContext);

    [LibraryImport("opengl32.dll", EntryPoint = "wglMakeCurrent")]
    internal static partial int wglMakeCurrent(nint deviceContext, nint openGlContext);

    [LibraryImport("opengl32.dll", EntryPoint = "wglGetProcAddress", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial nint wglGetProcAddress(string procedureName);

    [StructLayout(LayoutKind.Sequential)]
    internal struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct POINT
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct MONITORINFO
    {
        public uint Size;
        public RECT Monitor;
        public RECT Work;
        public uint Flags;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct WINDOWPLACEMENT
    {
        public uint Length;
        public uint Flags;
        public uint ShowCommand;
        public POINT MinPosition;
        public POINT MaxPosition;
        public RECT NormalPosition;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct MSG
    {
        public nint WindowHandle;
        public uint Message;
        public nint WParam;
        public nint LParam;
        public uint Time;
        public POINT Point;
        public uint Private;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct RAWINPUTDEVICE
    {
        public ushort UsagePage;
        public ushort Usage;
        public uint Flags;
        public nint Target;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct RAWINPUTHEADER
    {
        public uint Type;
        public uint Size;
        public nint Device;
        public nint WParam;
    }

    /// <summary>The mouse union: the button fields share the 32-bit slot at offset 4 with the native <c>ulButtons</c> field.</summary>
    [StructLayout(LayoutKind.Explicit)]
    internal struct RAWMOUSE
    {
        [FieldOffset(0)]
        public ushort Flags;

        [FieldOffset(4)]
        public ushort ButtonFlags;

        [FieldOffset(6)]
        public ushort ButtonData;

        [FieldOffset(8)]
        public uint RawButtons;

        [FieldOffset(12)]
        public int LastX;

        [FieldOffset(16)]
        public int LastY;

        [FieldOffset(20)]
        public uint ExtraInformation;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct RAWINPUT
    {
        public RAWINPUTHEADER Header;
        public RAWMOUSE Mouse;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct WNDCLASSEXW
    {
        public uint Size;
        public uint Style;
        public nint WindowProc;
        public int ClassExtra;
        public int WindowExtra;
        public nint Instance;
        public nint Icon;
        public nint Cursor;
        public nint BackgroundBrush;
        public nint MenuName;
        public nint ClassName;
        public nint SmallIcon;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct PIXELFORMATDESCRIPTOR
    {
        public ushort Size;
        public ushort Version;
        public uint Flags;
        public byte PixelType;
        public byte ColorBits;
        public byte RedBits;
        public byte RedShift;
        public byte GreenBits;
        public byte GreenShift;
        public byte BlueBits;
        public byte BlueShift;
        public byte AlphaBits;
        public byte AlphaShift;
        public byte AccumBits;
        public byte AccumRedBits;
        public byte AccumGreenBits;
        public byte AccumBlueBits;
        public byte AccumAlphaBits;
        public byte DepthBits;
        public byte StencilBits;
        public byte AuxBuffers;
        public byte LayerType;
        public byte Reserved;
        public uint LayerMask;
        public uint VisibleMask;
        public uint DamageMask;
    }
}
