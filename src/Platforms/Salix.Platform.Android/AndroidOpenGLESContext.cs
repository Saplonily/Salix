using System.Runtime.InteropServices;
using Android.Opengl;
using Android.Views;
using static Android.Opengl.EGL14;

namespace Salix.Platform.Android;

internal sealed partial class AndroidOpenGLESContext : IOpenGLESPlatformContext
{
    private const int Colorspace = 0x309D, Srgb = 0x3089, Linear = 0x308A;
    private EGLDisplay _display = EglNoDisplay!;
    private EGLConfig _config = null!;
    private EGLContext _context = EglNoContext!;
    private EGLSurface _surface = EglNoSurface!;
    private EGLSurface _parkingSurface = EglNoSurface!;
    private Surface? _window;
    private int[] _surfaceAttributes = [EglNone];
    private nint _gles;
    private bool _surfaceless;

    internal AndroidOpenGLESContext(Surface surface) => _window = surface;

    internal bool IsLost { get; private set; }

    public void Initialize(bool debugContext, int depthBits, int stencilBits, bool srgbBackbuffer)
    {
        EGLDisplay display = EglGetDisplay(EglDefaultDisplay)!;
        Check(!display.Equals(EglNoDisplay), "eglGetDisplay");
        int[] major = new int[1], minor = new int[1];
        Check(EglInitialize(display, major, 0, minor, 0), "eglInitialize");
        _display = display;
        string[] extensions = EglQueryString(display, EglExtensions)!.Split(' ');
        bool egl15 = major[0] > 1 || (major[0] == 1 && minor[0] >= 5);
        _surfaceless = egl15 || extensions.Contains("EGL_KHR_surfaceless_context");
        if (egl15 || extensions.Contains("EGL_KHR_gl_colorspace"))
            _surfaceAttributes = [Colorspace, srgbBackbuffer ? Srgb : Linear, EglNone];
        else if (srgbBackbuffer)
            throw new SalixBackendException(SR.SrgbUnavailable);

        _config = ChooseConfig(depthBits, stencilBits);
        int[] attributes = debugContext
            ? [EglContextClientVersion, 3, EGLExt.EglContextFlagsKhr, 1, EglNone]
            : [EglContextClientVersion, 3, EglNone];
        _context = EglCreateContext(display, _config, EglNoContext, attributes, 0)!;
        Check(!_context.Equals(EglNoContext), "eglCreateContext");
        Attach(_window!);
        _gles = NativeLibrary.Load("libGLESv3.so");
    }

    private EGLConfig ChooseConfig(int depthBits, int stencilBits)
    {
        int surfaces = _surfaceless ? EglWindowBit : EglWindowBit | EglPbufferBit;
        int[] exact = [EglRedSize, 8, EglGreenSize, 8, EglBlueSize, 8, EglAlphaSize, 8,
            EglDepthSize, depthBits, EglStencilSize, stencilBits, EglSampleBuffers, 0];
        int[] attributes = [EglSurfaceType, surfaces, EglRenderableType, EGLExt.EglOpenglEs3BitKhr, .. exact, EglNone];
        int[] count = new int[1], value = new int[1];
        Check(EglChooseConfig(_display, attributes, 0, null, 0, 0, count, 0), "eglChooseConfig");
        if (count[0] == 0) throw new SalixBackendException(SR.NoConfig(depthBits, stencilBits));
        EGLConfig[] configs = new EGLConfig[count[0]];
        Check(EglChooseConfig(_display, attributes, 0, configs, 0, configs.Length, count, 0), "eglChooseConfig");
        // eglChooseConfig treats component sizes and sample counts as lower bounds.
        foreach (EGLConfig config in configs.AsSpan(0, count[0]))
        {
            int i = 0;
            for (; i < exact.Length; i += 2)
            {
                Check(EglGetConfigAttrib(_display, config, exact[i], value, 0), "eglGetConfigAttrib");
                if (value[0] != exact[i + 1]) break;
            }
            if (i == exact.Length) return config;
        }
        throw new SalixBackendException(SR.NoConfig(depthBits, stencilBits));
    }

    internal void Attach(Surface window)
    {
        _window = window;
        _surface = EglCreateWindowSurface(_display, _config, window, _surfaceAttributes, 0)!;
        Check(!_surface.Equals(EglNoSurface), "eglCreateWindowSurface");
        Check(EglMakeCurrent(_display, _surface, _surface, _context), "eglMakeCurrent");
    }

    internal void Detach()
    {
        // Unload can run after SurfaceDestroyed. Keep the context current for resource disposal.
        if (!_surfaceless && _parkingSurface.Equals(EglNoSurface))
        {
            _parkingSurface = EglCreatePbufferSurface(_display, _config, [EglWidth, 1, EglHeight, 1, EglNone], 0)!;
            Check(!_parkingSurface.Equals(EglNoSurface), "eglCreatePbufferSurface");
        }
        Check(EglMakeCurrent(_display, _parkingSurface, _parkingSurface, _context), "eglMakeCurrent");
        Check(EglDestroySurface(_display, _surface), "eglDestroySurface");
        _surface = EglNoSurface!;
        _window = null;
    }

    public nint GetProcedureAddress(string procedureName) =>
        NativeLibrary.TryGetExport(_gles, procedureName, out nint address) ? address : EglGetProcAddress(procedureName);

    [LibraryImport("libEGL.so", EntryPoint = "eglGetProcAddress", StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint EglGetProcAddress(string procedureName);

    public void SetSwapInterval(int interval) => Check(EglSwapInterval(_display, interval == -1 ? 1 : interval), "eglSwapInterval");

    public void SwapBuffers() => Check(EglSwapBuffers(_display, _surface), "eglSwapBuffers");

    public void Dispose()
    {
        if (_display.Equals(EglNoDisplay)) return;
        EglMakeCurrent(_display, EglNoSurface, EglNoSurface, EglNoContext);
        if (!_surface.Equals(EglNoSurface)) EglDestroySurface(_display, _surface);
        if (!_parkingSurface.Equals(EglNoSurface)) EglDestroySurface(_display, _parkingSurface);
        if (!_context.Equals(EglNoContext)) EglDestroyContext(_display, _context);
        EglTerminate(_display);
        EglReleaseThread();
        _display = EglNoDisplay!;
        _window = null;
        if (_gles != 0) NativeLibrary.Free(_gles);
    }

    private void Check(bool success, string operation)
    {
        if (success) return;
        int error = EglGetError();
        IsLost = error == EglContextLost;
        throw new SalixBackendException(SR.EglFailed(operation, error));
    }
}
