using System.Globalization;
using System.Runtime.InteropServices;

namespace Salix.Platform.Linux;

/// <summary>GLX context provider for an X11 window.</summary>
internal sealed class LinuxOpenGLContext : IOpenGLPlatformContext
{
    private readonly X11Runtime _runtime;
    private readonly LinuxWindow _window;

    private Glx.CreateContextAttribsDelegate? _createContextAttribs;
    private Glx.SwapIntervalExtensionDelegate? _swapIntervalExtension;
    private Glx.SwapIntervalMesaDelegate? _swapIntervalMesa;
    private Glx.SwapIntervalSgiDelegate? _swapIntervalSgi;
    private bool _supportsAdaptiveSwapInterval;
    private nint _framebufferConfig;
    private nint _context;
    private bool _initialized;
    private bool _disposed;

    internal LinuxOpenGLContext(X11Runtime runtime, LinuxWindow window)
    {
        _runtime = runtime;
        _window = window;
    }

    public bool Initialize(int majorVersion, int minorVersion, bool coreProfile, bool debugContext, int depthBits, int stencilBits, bool srgbBackbuffer)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _runtime.EnsureMainThread();

        if (_initialized)
        {
            return false;
        }

        _framebufferConfig = Glx.ChooseFramebufferConfig(
            _runtime.Display,
            X11.XDefaultScreen(_runtime.Display),
            depthBits,
            stencilBits,
            srgbBackbuffer,
            out X11.XVisualInfo visual);

        if (_framebufferConfig == 0 || visual.Visual == 0)
        {
            return false;
        }

        try
        {
            _window.CreateNativeWindow(visual);

            nint createContextAddress = Glx.GetProcAddress("glXCreateContextAttribsARB");
            if (createContextAddress == 0)
            {
                _window.DestroyNativeWindow();
                return false;
            }

            _createContextAttribs = Marshal.GetDelegateForFunctionPointer<Glx.CreateContextAttribsDelegate>(createContextAddress);
            int[] attributes = CreateContextAttributes(majorVersion, minorVersion, coreProfile, debugContext);
            _context = _createContextAttribs(_runtime.Display, _framebufferConfig, 0, 1, attributes);
            if (_context == 0)
            {
                _window.DestroyNativeWindow();
                return false;
            }

            if (Glx.glXMakeCurrent(_runtime.Display, _window.X11Handle, _context) != 0)
            {
                ValidateContext(majorVersion, minorVersion, coreProfile, debugContext);
                LoadSwapIntervalExtensions();
                _initialized = true;
                return true;
            }

            throw new SalixBackendException(SR.MakeCurrentFailed);
        }
        catch
        {
            Glx.glXMakeCurrent(_runtime.Display, 0, 0);
            DestroyContext();
            _window.DestroyNativeWindow();
            throw;
        }
    }

    public void MakeCurrent()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _runtime.EnsureMainThread();

        if (!_initialized)
        {
            throw new InvalidOperationException(SR.ContextNotInitialized);
        }

        if (Glx.glXMakeCurrent(_runtime.Display, _window.X11Handle, _context) == 0)
        {
            throw new SalixBackendException(SR.MakeCurrentFailed);
        }
    }

    public void ClearCurrent()
    {
        if (_disposed)
        {
            return;
        }

        _runtime.EnsureMainThread();
        Glx.glXMakeCurrent(_runtime.Display, 0, 0);
    }

    public void SwapBuffers()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _runtime.EnsureMainThread();

        if (!_initialized)
        {
            throw new InvalidOperationException(SR.ContextNotInitialized);
        }

        Glx.glXSwapBuffers(_runtime.Display, _window.X11Handle);
    }

    public void SetSwapInterval(int interval)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _runtime.EnsureMainThread();

        if (!_initialized)
        {
            throw new InvalidOperationException(SR.ContextNotInitialized);
        }

        if (Glx.glXGetCurrentContext() != _context)
        {
            throw new InvalidOperationException(SR.ContextNotCurrent);
        }

        if (interval < 0)
        {
            interval = _supportsAdaptiveSwapInterval ? -1 : 1;
        }

        if (_swapIntervalExtension is not null)
        {
            _swapIntervalExtension(_runtime.Display, _window.X11Handle, interval);
        }
        else if (_swapIntervalMesa is not null)
        {
            _swapIntervalMesa((uint)interval);
        }
        else if (_swapIntervalSgi is not null && interval > 0)
        {
            _swapIntervalSgi(interval);
        }
    }

    public nint GetProcedureAddress(string procedureName)
    {
        ArgumentNullException.ThrowIfNull(procedureName);
        ObjectDisposedException.ThrowIf(_disposed, this);
        _runtime.EnsureMainThread();
        return Glx.GetProcAddress(procedureName);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _runtime.EnsureMainThread();
        _disposed = true;

        if (_context != 0)
        {
            Glx.glXMakeCurrent(_runtime.Display, 0, 0);
            DestroyContext();
        }

        _initialized = false;
    }

    private static int[] CreateContextAttributes(int majorVersion, int minorVersion, bool coreProfile, bool debugContext)
    {
        List<int> attributes =
        [
            Glx.ContextMajorVersion, majorVersion,
            Glx.ContextMinorVersion, minorVersion
        ];

        if (coreProfile)
        {
            attributes.Add(Glx.ContextProfileMask);
            attributes.Add(Glx.CoreProfileBit);
        }

        if (debugContext)
        {
            attributes.Add(Glx.ContextFlags);
            attributes.Add(Glx.DebugBit);
        }

        attributes.Add(0);
        return attributes.ToArray();
    }

    private void ValidateContext(int majorVersion, int minorVersion, bool coreProfile, bool debugContext)
    {
        nint versionPointer = Glx.glGetString(Glx.OpenGlVersion);
        string version = versionPointer == 0
            ? string.Empty
            : Marshal.PtrToStringAnsi(versionPointer) ?? string.Empty;

        if (!TryParseVersion(version, out int actualMajor, out int actualMinor)
            || actualMajor < majorVersion
            || actualMajor == majorVersion && actualMinor < minorVersion)
        {
            throw new SalixBackendException(SR.ContextVersionMismatch(version, majorVersion, minorVersion));
        }

        if (coreProfile)
        {
            Glx.glGetIntegerv(Glx.OpenGlContextProfileMask, out int profileMask);
            if ((profileMask & Glx.CoreProfileBit) == 0)
            {
                throw new SalixBackendException(SR.CoreProfileUnavailable);
            }
        }

        if (debugContext)
        {
            Glx.glGetIntegerv(Glx.OpenGlContextFlags, out int contextFlags);
            if ((contextFlags & 0x00000002) == 0)
            {
                throw new SalixBackendException(SR.DebugContextUnavailable);
            }
        }
    }

    private void LoadSwapIntervalExtensions()
    {
        // glXGetProcAddress can return a dispatch stub even for extensions unavailable on this screen.
        nint pointer = Glx.glXQueryExtensionsString(_runtime.Display, X11.XDefaultScreen(_runtime.Display));
        string[] extensions = Marshal.PtrToStringAnsi(pointer)?.Split(' ', StringSplitOptions.RemoveEmptyEntries) ?? [];
        if (extensions.Contains("GLX_EXT_swap_control"))
        {
            _swapIntervalExtension = GetDelegate<Glx.SwapIntervalExtensionDelegate>("glXSwapIntervalEXT");
            _supportsAdaptiveSwapInterval = _swapIntervalExtension is not null && extensions.Contains("GLX_EXT_swap_control_tear");
        }

        if (_swapIntervalExtension is null && extensions.Contains("GLX_MESA_swap_control"))
        {
            _swapIntervalMesa = GetDelegate<Glx.SwapIntervalMesaDelegate>("glXSwapIntervalMESA");
        }

        if (_swapIntervalExtension is null && _swapIntervalMesa is null && extensions.Contains("GLX_SGI_swap_control"))
        {
            _swapIntervalSgi = GetDelegate<Glx.SwapIntervalSgiDelegate>("glXSwapIntervalSGI");
        }
    }

    private static T? GetDelegate<T>(string procedureName) where T : Delegate
    {
        nint address = Glx.GetProcAddress(procedureName);
        return address == 0 ? null : Marshal.GetDelegateForFunctionPointer<T>(address);
    }

    private void DestroyContext()
    {
        if (_context == 0)
        {
            return;
        }

        Glx.glXDestroyContext(_runtime.Display, _context);
        _context = 0;
    }

    private static bool TryParseVersion(string text, out int major, out int minor)
    {
        major = 0;
        minor = 0;
        string[] parts = text.Split([' ', '.'], StringSplitOptions.RemoveEmptyEntries);
        return parts.Length >= 2
            && int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out major)
            && int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out minor);
    }
}
