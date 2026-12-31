using System.Runtime.InteropServices;

namespace Salix.Platform.Linux;

// The layouts and entry points follow Avalonia's MIT-licensed X11 interop definitions,
// reduced to the window, input, and GLX surface operations used by this backend.
internal static unsafe class X11
{
    internal const string LibraryName = "libX11.so.6";

    internal const int AllocNone = 0;
    internal const int InputOutput = 1;
    internal const int CurrentTime = 0;
    internal const int Success = 0;
    internal const nint XAAtom = 4;
    internal const int PropModeAppend = 2;

    internal const int KeyPress = 2;
    internal const int KeyRelease = 3;
    internal const int ButtonPress = 4;
    internal const int ButtonRelease = 5;
    internal const int MotionNotify = 6;
    internal const int FocusIn = 9;
    internal const int FocusOut = 10;
    internal const int DestroyNotify = 17;
    internal const int UnmapNotify = 18;
    internal const int MapNotify = 19;
    internal const int ConfigureNotify = 22;
    internal const int PropertyNotify = 28;
    internal const int ClientMessage = 33;

    internal const int CWColormap = 1 << 13;
    internal const int CWEventMask = 1 << 11;

    internal const int KeyPressMask = 1 << 0;
    internal const int KeyReleaseMask = 1 << 1;
    internal const int ButtonPressMask = 1 << 2;
    internal const int ButtonReleaseMask = 1 << 3;
    internal const int PointerMotionMask = 1 << 6;
    internal const int StructureNotifyMask = 1 << 17;
    internal const int SubstructureNotifyMask = 1 << 19;
    internal const int SubstructureRedirectMask = 1 << 20;
    internal const int FocusChangeMask = 1 << 21;
    internal const int PropertyChangeMask = 1 << 22;

    internal const int GrabModeAsync = 1;
    internal const int GrabSuccess = 0;

    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
    internal static extern int XInitThreads();

    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
    internal static extern nint XOpenDisplay(nint displayName);

    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
    internal static extern int XCloseDisplay(nint display);

    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
    internal static extern nint XDefaultRootWindow(nint display);

    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
    internal static extern int XDefaultScreen(nint display);

    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
    internal static extern nint XCreateWindow(
        nint display,
        nint parent,
        int x,
        int y,
        int width,
        int height,
        int borderWidth,
        int depth,
        int windowClass,
        nint visual,
        nuint valueMask,
        ref XSetWindowAttributes attributes);

    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
    internal static extern nint XCreateColormap(nint display, nint window, nint visual, int allocType);

    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
    internal static extern int XFreeColormap(nint display, nint colormap);

    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
    internal static extern int XDestroyWindow(nint display, nint window);

    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
    internal static extern nint XSelectInput(nint display, nint window, nint eventMask);

    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
    internal static extern int XMapWindow(nint display, nint window);

    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
    internal static extern int XUnmapWindow(nint display, nint window);

    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
    internal static extern int XMoveResizeWindow(nint display, nint window, int x, int y, int width, int height);

    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
    internal static extern int XResizeWindow(nint display, nint window, int width, int height);

    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
    internal static extern int XFlush(nint display);

    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
    internal static extern int XFree(nint data);

    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
    internal static extern int XPending(nint display);

    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
    internal static extern int XNextEvent(nint display, XEvent* eventData);

    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
    internal static extern int XPeekEvent(nint display, XEvent* eventData);

    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
    internal static extern int XSendEvent(nint display, nint window, int propagate, nint eventMask, XEvent* eventData);

    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
    internal static extern nint XInternAtom(
        nint display,
        [MarshalAs(UnmanagedType.LPStr)] string atomName,
        int onlyIfExists);

    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
    internal static extern int XSetWMProtocols(nint display, nint window, nint[] protocols, int count);

    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
    internal static extern int XStoreName(nint display, nint window, nint windowName);

    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
    private static extern int XGetWindowProperty(
        nint display,
        nint window,
        nint property,
        nint offset,
        nint length,
        int delete,
        nint requestedType,
        out nint actualType,
        out int actualFormat,
        out nuint itemCount,
        out nuint bytesAfter,
        out nint data);

    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
    internal static extern int XChangeProperty(
        nint display,
        nint window,
        nint property,
        nint type,
        int format,
        int mode,
        nint data,
        int elementCount);

    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
    internal static extern int XSetWMNormalHints(nint display, nint window, ref XSizeHints hints);

    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
    internal static extern int XGetInputFocus(nint display, out nint focus, out int revertTo);

    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
    internal static extern int XQueryPointer(
        nint display,
        nint window,
        out nint root,
        out nint child,
        out int rootX,
        out int rootY,
        out int windowX,
        out int windowY,
        out uint mask);

    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
    internal static extern nint XWarpPointer(
        nint display,
        nint source,
        nint destination,
        int sourceX,
        int sourceY,
        uint sourceWidth,
        uint sourceHeight,
        int destinationX,
        int destinationY);

    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
    internal static extern int XGrabPointer(
        nint display,
        nint grabWindow,
        int ownerEvents,
        nint eventMask,
        int pointerMode,
        int keyboardMode,
        nint confineTo,
        nint cursor,
        int time);

    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
    internal static extern int XUngrabPointer(nint display, int time);

    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
    internal static extern int XDefineCursor(nint display, nint window, nint cursor);

    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
    internal static extern int XUndefineCursor(nint display, nint window);

    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
    internal static extern nint XCreateBitmapFromData(nint display, nint drawable, byte* data, int width, int height);

    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
    internal static extern nint XCreatePixmapCursor(
        nint display,
        nint source,
        nint mask,
        ref XColor foreground,
        ref XColor background,
        uint xHot,
        uint yHot);

    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
    internal static extern int XFreePixmap(nint display, nint pixmap);

    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
    internal static extern int XFreeCursor(nint display, nint cursor);

    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
    internal static extern int XkbSetDetectableAutoRepeat(nint display, int detectable, nint supported);

    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
    internal static extern int XLookupString(XKeyEvent* eventData, byte* buffer, int bufferLength, out nint keySymbol, nint composeStatus);

    internal static bool PropertyContainsAtoms(nint display, nint window, nint property, params ReadOnlySpan<nint> atoms)
    {
        int status = XGetWindowProperty(display, window, property, 0, int.MaxValue, 0, XAAtom,
            out nint type, out int format, out nuint count, out _, out nint data);
        try
        {
            if (status != Success || type != XAAtom || format != 32 || data == 0)
            {
                return false;
            }

            // Xlib expands format-32 property elements to native longs, including on LP64.
            ReadOnlySpan<nint> values = new((void*)data, checked((int)count));
            foreach (nint atom in atoms)
            {
                if (!values.Contains(atom))
                {
                    return false;
                }
            }

            return true;
        }
        finally
        {
            if (data != 0)
            {
                XFree(data);
            }
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct XSetWindowAttributes
    {
        internal nint BackgroundPixmap;
        internal nint BackgroundPixel;
        internal nint BorderPixmap;
        internal nint BorderPixel;
        internal int BitGravity;
        internal int WinGravity;
        internal int BackingStore;
        internal nint BackingPlanes;
        internal nint BackingPixel;
        internal int SaveUnder;
        internal nint EventMask;
        internal nint DoNotPropagateMask;
        internal int OverrideRedirect;
        internal nint Colormap;
        internal nint Cursor;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct XSizeHints
    {
        internal nint Flags;
        internal int X;
        internal int Y;
        internal int Width;
        internal int Height;
        internal int MinimumWidth;
        internal int MinimumHeight;
        internal int MaximumWidth;
        internal int MaximumHeight;
        internal int WidthIncrement;
        internal int HeightIncrement;
        internal int MinimumAspectX;
        internal int MinimumAspectY;
        internal int MaximumAspectX;
        internal int MaximumAspectY;
        internal int BaseWidth;
        internal int BaseHeight;
        internal int WinGravity;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 2)]
    internal struct XColor
    {
        internal nint Pixel;
        internal ushort Red;
        internal ushort Green;
        internal ushort Blue;
        internal byte Flags;
        internal byte Pad;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct XAnyEvent
    {
        internal int Type;
        internal nint Serial;
        internal int SendEvent;
        internal nint Display;
        internal nint Window;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct XKeyEvent
    {
        internal int Type;
        internal nint Serial;
        internal int SendEvent;
        internal nint Display;
        internal nint Window;
        internal nint Root;
        internal nint Subwindow;
        internal nint Time;
        internal int X;
        internal int Y;
        internal int RootX;
        internal int RootY;
        internal uint State;
        internal int KeyCode;
        internal int SameScreen;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct XButtonEvent
    {
        internal int Type;
        internal nint Serial;
        internal int SendEvent;
        internal nint Display;
        internal nint Window;
        internal nint Root;
        internal nint Subwindow;
        internal nint Time;
        internal int X;
        internal int Y;
        internal int RootX;
        internal int RootY;
        internal uint State;
        internal int Button;
        internal int SameScreen;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct XMotionEvent
    {
        internal int Type;
        internal nint Serial;
        internal int SendEvent;
        internal nint Display;
        internal nint Window;
        internal nint Root;
        internal nint Subwindow;
        internal nint Time;
        internal int X;
        internal int Y;
        internal int RootX;
        internal int RootY;
        internal uint State;
        internal byte IsHint;
        internal int SameScreen;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct XFocusChangeEvent
    {
        internal int Type;
        internal nint Serial;
        internal int SendEvent;
        internal nint Display;
        internal nint Window;
        internal int Mode;
        internal int Detail;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct XUnmapEvent
    {
        internal int Type;
        internal nint Serial;
        internal int SendEvent;
        internal nint Display;
        internal nint Event;
        internal nint Window;
        internal int FromConfigure;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct XMapEvent
    {
        internal int Type;
        internal nint Serial;
        internal int SendEvent;
        internal nint Display;
        internal nint Event;
        internal nint Window;
        internal int OverrideRedirect;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct XConfigureEvent
    {
        internal int Type;
        internal nint Serial;
        internal int SendEvent;
        internal nint Display;
        internal nint Event;
        internal nint Window;
        internal int X;
        internal int Y;
        internal int Width;
        internal int Height;
        internal int BorderWidth;
        internal nint Above;
        internal int OverrideRedirect;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct XPropertyEvent
    {
        internal int Type;
        internal nint Serial;
        internal int SendEvent;
        internal nint Display;
        internal nint Window;
        internal nint Atom;
        internal nint Time;
        internal int State;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct XClientMessageEvent
    {
        internal int Type;
        internal nint Serial;
        internal int SendEvent;
        internal nint Display;
        internal nint Window;
        internal nint MessageType;
        internal int Format;
        internal nint Data0;
        internal nint Data1;
        internal nint Data2;
        internal nint Data3;
        internal nint Data4;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct XVisualInfo
    {
        internal nint Visual;
        internal nint VisualId;
        internal int Screen;
        internal int Depth;
        internal int Class;
        internal nint RedMask;
        internal nint GreenMask;
        internal nint BlueMask;
        internal int ColormapSize;
        internal int BitsPerRgb;
    }

    [StructLayout(LayoutKind.Explicit, Size = 192)]
    internal struct XEvent
    {
        [FieldOffset(0)]
        internal int Type;

        [FieldOffset(0)]
        internal XAnyEvent AnyEvent;

        [FieldOffset(0)]
        internal XKeyEvent KeyEvent;

        [FieldOffset(0)]
        internal XButtonEvent ButtonEvent;

        [FieldOffset(0)]
        internal XMotionEvent MotionEvent;

        [FieldOffset(0)]
        internal XFocusChangeEvent FocusChangeEvent;

        [FieldOffset(0)]
        internal XUnmapEvent UnmapEvent;

        [FieldOffset(0)]
        internal XMapEvent MapEvent;

        [FieldOffset(0)]
        internal XConfigureEvent ConfigureEvent;

        [FieldOffset(0)]
        internal XPropertyEvent PropertyEvent;

        [FieldOffset(0)]
        internal XClientMessageEvent ClientMessageEvent;
    }
}
