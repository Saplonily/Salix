using System.Runtime.InteropServices;
using static Salix.Platform.Win32.Win32NativeMethods;

namespace Salix.Platform.Win32;

/// <summary>WGL context provider: probes WGL extensions and creates/switches the OpenGL context on the window device context.</summary>
internal sealed unsafe class Win32OpenGLContext : IOpenGLPlatformContext
{
    private readonly nint _deviceContext;
    private readonly nint _instance;
    private readonly string _className;

    private nint _openGl32Module;
    private nint _context;
    private delegate* unmanaged<nint, int*, float*, uint, int*, uint*, int> _choosePixelFormatArb;
    private delegate* unmanaged<nint, nint, int*, nint> _createContextAttribsArb;
    private delegate* unmanaged<int, int> _swapIntervalExt;
    private bool _supportsAdaptiveSwapInterval;
    private bool _initialized;
    private bool _disposed;

    internal Win32OpenGLContext(nint deviceContext, nint instanceHandle, string className)
    {
        _deviceContext = deviceContext;
        _instance = instanceHandle;
        _className = className;
    }

    public bool Initialize(int majorVersion, int minorVersion, bool coreProfile, bool debugContext, int depthBits, int stencilBits, bool srgbBackbuffer)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (_initialized)
        {
            return false;
        }

        if (!ProbeExtensions())
        {
            return false;
        }

        // Without wglCreateContextAttribsARB the requested version and profile cannot be selected.
        if (_createContextAttribsArb == null)
        {
            return false;
        }

        int pixelFormat = ChooseWindowPixelFormat(depthBits, stencilBits, srgbBackbuffer);
        if (pixelFormat == 0)
        {
            return false;
        }

        PIXELFORMATDESCRIPTOR formatDescriptor = default;
        Win32NativeMethods.DescribePixelFormat(_deviceContext, pixelFormat, (uint)sizeof(PIXELFORMATDESCRIPTOR), ref formatDescriptor);

        if (Win32NativeMethods.SetPixelFormat(_deviceContext, pixelFormat, ref formatDescriptor) == 0)
        {
            return false;
        }

        _context = CreateContext(majorVersion, minorVersion, coreProfile, debugContext);
        if (_context == 0)
        {
            return false;
        }

        if (Win32NativeMethods.wglMakeCurrent(_deviceContext, _context) == 0)
        {
            Win32NativeMethods.wglDeleteContext(_context);
            _context = 0;
            return false;
        }

        LoadSwapIntervalExtensions();
        _initialized = true;
        return true;
    }

    public void MakeCurrent()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        Win32NativeMethods.wglMakeCurrent(_deviceContext, _context);
    }

    public void ClearCurrent() => Win32NativeMethods.wglMakeCurrent(0, 0);

    public void SwapBuffers() => Win32NativeMethods.SwapBuffers(_deviceContext);

    public void SetSwapInterval(int interval)
    {
        if (_swapIntervalExt == null)
        {
            return;
        }

        if (interval < 0)
        {
            if (_supportsAdaptiveSwapInterval && _swapIntervalExt(interval) != 0)
            {
                return;
            }

            interval = 1;
        }

        _swapIntervalExt(interval);
    }

    public nint GetProcedureAddress(string procedureName)
    {
        ArgumentNullException.ThrowIfNull(procedureName);

        nint address = Win32NativeMethods.wglGetProcAddress(procedureName);
        if (!IsInvalidProcedureAddress(address))
        {
            return address;
        }

        EnsureOpenGl32Loaded();
        return NativeLibrary.TryGetExport(_openGl32Module, procedureName, out nint export) ? export : 0;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        if (_context != 0)
        {
            Win32NativeMethods.wglMakeCurrent(0, 0);
            Win32NativeMethods.wglDeleteContext(_context);
            _context = 0;
        }
    }

    /// <summary>Creates a legacy context on a temporary hidden window to resolve WGL extension entry points.</summary>
    private bool ProbeExtensions()
    {
        nint probeWindow = Win32NativeMethods.CreateWindowExW(
            0,
            _className,
            string.Empty,
            WS_POPUP,
            CW_USEDEFAULT,
            CW_USEDEFAULT,
            1,
            1,
            0,
            0,
            _instance,
            0);

        if (probeWindow == 0)
        {
            return false;
        }

        nint probeDeviceContext = Win32NativeMethods.GetDC(probeWindow);
        nint probeContext = 0;
        bool probed = false;

        try
        {
            PIXELFORMATDESCRIPTOR formatDescriptor = CreateDefaultFormatDescriptor();
            int pixelFormat = Win32NativeMethods.ChoosePixelFormat(probeDeviceContext, ref formatDescriptor);

            probed = pixelFormat != 0
                && Win32NativeMethods.SetPixelFormat(probeDeviceContext, pixelFormat, ref formatDescriptor) != 0;

            if (probed)
            {
                probeContext = Win32NativeMethods.wglCreateContext(probeDeviceContext);
                probed = probeContext != 0
                    && Win32NativeMethods.wglMakeCurrent(probeDeviceContext, probeContext) != 0;
            }

            if (probed)
            {
                _choosePixelFormatArb = (delegate* unmanaged<nint, int*, float*, uint, int*, uint*, int>)ResolveExtension("wglChoosePixelFormatARB");
                _createContextAttribsArb = (delegate* unmanaged<nint, nint, int*, nint>)ResolveExtension("wglCreateContextAttribsARB");
            }
        }
        finally
        {
            Win32NativeMethods.wglMakeCurrent(0, 0);

            if (probeContext != 0)
            {
                Win32NativeMethods.wglDeleteContext(probeContext);
            }

            // The DC of a CS_OWNDC window is released when the window is destroyed.
            Win32NativeMethods.DestroyWindow(probeWindow);
        }

        return probed;
    }

    private void LoadSwapIntervalExtensions()
    {
        var getExtensionsArb = (delegate* unmanaged<nint, nint>)ResolveExtension("wglGetExtensionsStringARB");
        nint pointer = getExtensionsArb == null ? 0 : getExtensionsArb(_deviceContext);
        if (pointer == 0)
        {
            var getExtensionsExt = (delegate* unmanaged<nint>)ResolveExtension("wglGetExtensionsStringEXT");
            pointer = getExtensionsExt == null ? 0 : getExtensionsExt();
        }

        string[]? extensions = Marshal.PtrToStringAnsi(pointer)?.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (extensions is null || extensions.Contains("WGL_EXT_swap_control"))
        {
            _swapIntervalExt = (delegate* unmanaged<int, int>)ResolveExtension("wglSwapIntervalEXT");
            _supportsAdaptiveSwapInterval = extensions?.Contains("WGL_EXT_swap_control_tear") == true;
        }
    }

    private int ChooseWindowPixelFormat(int depthBits, int stencilBits, bool srgbBackbuffer)
    {
        if (_choosePixelFormatArb != null)
        {
            int* attributes = stackalloc int[24];
            int attributeIndex = 0;
            attributes[attributeIndex++] = WGL_DRAW_TO_WINDOW_ARB;
            attributes[attributeIndex++] = 1;
            attributes[attributeIndex++] = WGL_SUPPORT_OPENGL_ARB;
            attributes[attributeIndex++] = 1;
            attributes[attributeIndex++] = WGL_DOUBLE_BUFFER_ARB;
            attributes[attributeIndex++] = 1;
            attributes[attributeIndex++] = WGL_PIXEL_TYPE_ARB;
            attributes[attributeIndex++] = WGL_TYPE_RGBA_ARB;
            attributes[attributeIndex++] = WGL_COLOR_BITS_ARB;
            attributes[attributeIndex++] = 32;
            attributes[attributeIndex++] = WGL_ALPHA_BITS_ARB;
            attributes[attributeIndex++] = 8;
            attributes[attributeIndex++] = WGL_DEPTH_BITS_ARB;
            attributes[attributeIndex++] = depthBits;
            attributes[attributeIndex++] = WGL_STENCIL_BITS_ARB;
            attributes[attributeIndex++] = stencilBits;
            if (srgbBackbuffer)
            {
                attributes[attributeIndex++] = WGL_FRAMEBUFFER_SRGB_CAPABLE_ARB;
                attributes[attributeIndex++] = 1;
            }

            attributes[attributeIndex] = 0;

            int format;
            uint formatCount;
            if (_choosePixelFormatArb(_deviceContext, attributes, null, 1, &format, &formatCount) != 0 && formatCount > 0)
            {
                return format;
            }
        }

        PIXELFORMATDESCRIPTOR formatDescriptor = CreateDefaultFormatDescriptor(depthBits, stencilBits);
        return Win32NativeMethods.ChoosePixelFormat(_deviceContext, ref formatDescriptor);
    }

    private nint CreateContext(int majorVersion, int minorVersion, bool coreProfile, bool debugContext)
    {
        int* attributes = stackalloc int[9];
        int index = 0;

        attributes[index++] = WGL_CONTEXT_MAJOR_VERSION_ARB;
        attributes[index++] = majorVersion;
        attributes[index++] = WGL_CONTEXT_MINOR_VERSION_ARB;
        attributes[index++] = minorVersion;

        if (coreProfile)
        {
            attributes[index++] = WGL_CONTEXT_PROFILE_MASK_ARB;
            attributes[index++] = WGL_CONTEXT_CORE_PROFILE_BIT_ARB;
        }

        if (debugContext)
        {
            attributes[index++] = WGL_CONTEXT_FLAGS_ARB;
            attributes[index++] = WGL_CONTEXT_DEBUG_BIT_ARB;
        }

        attributes[index] = 0;

        return _createContextAttribsArb(_deviceContext, 0, attributes);
    }

    private nint ResolveExtension(string procedureName)
    {
        nint address = Win32NativeMethods.wglGetProcAddress(procedureName);
        if (!IsInvalidProcedureAddress(address))
        {
            return address;
        }

        EnsureOpenGl32Loaded();
        return NativeLibrary.TryGetExport(_openGl32Module, procedureName, out nint export) ? export : 0;
    }

    private void EnsureOpenGl32Loaded()
    {
        // The opengl32 handle lives as long as the process: extension entry points come from that module, so unloading it early would invalidate resolved pointers.
        if (_openGl32Module == 0)
        {
            _openGl32Module = NativeLibrary.Load("opengl32.dll");
        }
    }

    private static bool IsInvalidProcedureAddress(nint address)
        => address == 0 || address == 1 || address == 2 || address == 3 || address == -1;

    private static PIXELFORMATDESCRIPTOR CreateDefaultFormatDescriptor(int depthBits = 24, int stencilBits = 8) => new()
    {
        Size = (ushort)sizeof(PIXELFORMATDESCRIPTOR),
        Version = 1,
        Flags = PFD_DRAW_TO_WINDOW | PFD_SUPPORT_OPENGL | PFD_DOUBLEBUFFER,
        PixelType = PFD_TYPE_RGBA,
        ColorBits = 32,
        AlphaBits = 8,
        DepthBits = (byte)depthBits,
        StencilBits = (byte)stencilBits,
        LayerType = PFD_MAIN_PLANE
    };
}
