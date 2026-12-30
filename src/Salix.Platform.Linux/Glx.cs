using System.Runtime.InteropServices;

namespace Salix.Platform.Linux;

// The GLX entry points mirror the small binding surface used by Avalonia's GLX backend.
internal static unsafe class Glx
{
    private const string LibraryName = "libGL.so.1";

    internal const int XRenderable = 0x8012;
    internal const int DrawableType = 0x8010;
    internal const int RenderType = 0x8011;
    internal const int RgbaBit = 0x00000001;
    internal const int WindowBit = 0x00000001;
    internal const int DoubleBuffer = 5;
    internal const int RedSize = 8;
    internal const int GreenSize = 9;
    internal const int BlueSize = 10;
    internal const int AlphaSize = 11;
    internal const int DepthSize = 12;
    internal const int StencilSize = 13;
    internal const int FramebufferSrgbCapable = 0x20B2;
    internal const int ContextMajorVersion = 0x2091;
    internal const int ContextMinorVersion = 0x2092;
    internal const int ContextProfileMask = 0x9126;
    internal const int ContextFlags = 0x2094;
    internal const int CoreProfileBit = 0x00000001;
    internal const int DebugBit = 0x00000001;
    internal const uint OpenGlVersion = 0x1F02;
    internal const uint OpenGlContextProfileMask = 0x9126;
    internal const uint OpenGlContextFlags = 0x821E;

    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
    internal static extern nint glXChooseFBConfig(nint display, int screen, int[] attributes, out int count);

    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
    internal static extern nint glXGetVisualFromFBConfig(nint display, nint config);

    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
    internal static extern int glXMakeCurrent(nint display, nint drawable, nint context);

    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
    internal static extern nint glXGetCurrentContext();

    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
    internal static extern nint glXGetProcAddressARB([MarshalAs(UnmanagedType.LPStr)] string procedureName);

    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
    internal static extern nint glXGetProcAddress([MarshalAs(UnmanagedType.LPStr)] string procedureName);

    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
    internal static extern void glXDestroyContext(nint display, nint context);

    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
    internal static extern void glXSwapBuffers(nint display, nint drawable);

    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
    internal static extern nint glXQueryExtensionsString(nint display, int screen);

    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
    internal static extern nint glGetString(uint name);

    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
    internal static extern void glGetIntegerv(uint name, out int value);

    internal static nint GetProcAddress(string procedureName)
    {
        nint address = glXGetProcAddressARB(procedureName);
        return address != 0 ? address : glXGetProcAddress(procedureName);
    }

    internal static nint ChooseFramebufferConfig(
        nint display,
        int screen,
        int depthBits,
        int stencilBits,
        bool srgbBackbuffer,
        out X11.XVisualInfo visual)
    {
        List<int> attributes =
        [
            XRenderable, 1,
            DrawableType, WindowBit,
            RenderType, RgbaBit,
            DoubleBuffer, 1,
            RedSize, 8,
            GreenSize, 8,
            BlueSize, 8,
            AlphaSize, 8,
            DepthSize, depthBits,
            StencilSize, stencilBits
        ];

        if (srgbBackbuffer)
        {
            attributes.Add(FramebufferSrgbCapable);
            attributes.Add(1);
        }

        attributes.Add(0);

        nint configs = glXChooseFBConfig(display, screen, attributes.ToArray(), out int count);
        if (configs == 0 || count <= 0)
        {
            visual = default;
            return 0;
        }

        nint selectedConfig = 0;
        X11.XVisualInfo selectedVisual = default;

        try
        {
            for (int index = 0; index < count; index++)
            {
                nint config = Marshal.ReadIntPtr(configs, index * IntPtr.Size);
                nint visualPointer = glXGetVisualFromFBConfig(display, config);
                if (visualPointer == 0)
                {
                    continue;
                }

                X11.XVisualInfo candidate = Marshal.PtrToStructure<X11.XVisualInfo>(visualPointer);
                X11.XFree(visualPointer);

                selectedConfig = config;
                selectedVisual = candidate;
                break;
            }
        }
        finally
        {
            X11.XFree(configs);
        }

        visual = selectedVisual;
        return selectedConfig;
    }

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    internal delegate nint CreateContextAttribsDelegate(
        nint display,
        nint config,
        nint shareContext,
        int direct,
        [In] int[] attributes);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    internal delegate void SwapIntervalExtensionDelegate(nint display, nint drawable, int interval);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    internal delegate int SwapIntervalMesaDelegate(uint interval);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    internal delegate int SwapIntervalSgiDelegate(int interval);
}
