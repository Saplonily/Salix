using System.Runtime.InteropServices;

namespace Salix.Tests.Graphics;

// A linear pbuffer deliberately ignores the requested encoding so the backend must check the actual surface.
internal sealed partial class EglTestWindow : IPlatformWindow, IOpenGLESPlatformContext
{
    private nint _display;
    private nint _context;
    private nint _surface;

    public string? MissingEntryPoint { get; init; }
    public bool HasContext => _context != 0;
    public int ClientWidth => 16;
    public int ClientHeight => 16;
    public float DpiScale => 1;
    public NativeWindowHandle NativeHandle => default;
    public bool IsFocused => true;
    public bool IsCursorCaptured => false;
    public bool IsMinimized => false;
    public bool IsClosing => false;
    public WindowMode Mode => WindowMode.Windowed;
    public bool CanChangeMode => false;
    public string Title { get; set; } = string.Empty;
    public bool TrySetMode(WindowMode mode) => false;
    public void SetCursorCaptured(bool captured) { }
    public void Show() { }
    public void Resize(int width, int height) => throw new NotSupportedException();
    public TFeature? GetFeature<TFeature>() where TFeature : class => this as TFeature;

    public void Initialize(bool debugContext, int depthBits, int stencilBits, bool srgbBackbuffer)
    {
        _display = eglGetDisplay(0);
        Require(_display != 0 && eglInitialize(_display, 0, 0) != 0);
        const int end = 0x3038;
        const int surfaceType = 0x3033, pbuffer = 1, renderableType = 0x3040, es3 = 0x40;
        const int red = 0x3024, green = 0x3023, blue = 0x3022, alpha = 0x3021, depth = 0x3025, stencil = 0x3026;
        int[] attributes = [surfaceType, pbuffer, renderableType, es3, red, 8, green, 8, blue, 8, alpha, 8,
            depth, depthBits, stencil, stencilBits, end];
        Require(eglChooseConfig(_display, attributes, out nint config, 1, out int count) != 0 && count == 1);
        const int clientVersion = 0x3098, width = 0x3057, height = 0x3056;
        _context = eglCreateContext(_display, config, 0, [clientVersion, 3, end]);
        Require(_context != 0);
        _surface = eglCreatePbufferSurface(_display, config, [width, ClientWidth, height, ClientHeight, end]);
        Require(_surface != 0 && eglMakeCurrent(_display, _surface, _surface, _context) != 0);
    }

    public nint GetProcedureAddress(string procedureName) => procedureName == MissingEntryPoint ? 0 : eglGetProcAddress(procedureName);
    public void SetSwapInterval(int interval) => Require(eglSwapInterval(_display, interval < 0 ? 1 : interval) != 0);
    public void SwapBuffers() => Require(eglSwapBuffers(_display, _surface) != 0);

    public void Dispose()
    {
        if (_display == 0) return;
        eglMakeCurrent(_display, 0, 0, 0);
        if (_surface != 0) eglDestroySurface(_display, _surface);
        if (_context != 0) eglDestroyContext(_display, _context);
        eglTerminate(_display);
        _surface = 0;
        _context = 0;
        _display = 0;
    }

    private static void Require(bool success)
    {
        if (!success) Assert.Fail($"EGL failed: 0x{eglGetError():X4}");
    }

    private const string Egl = "libEGL";
    [LibraryImport(Egl)] private static partial nint eglGetDisplay(nint nativeDisplay);
    [LibraryImport(Egl)] private static partial int eglInitialize(nint display, nint major, nint minor);
    [LibraryImport(Egl)] private static partial int eglChooseConfig(nint display, int[] attributes, out nint config, int size, out int count);
    [LibraryImport(Egl)] private static partial nint eglCreateContext(nint display, nint config, nint shared, int[] attributes);
    [LibraryImport(Egl)] private static partial nint eglCreatePbufferSurface(nint display, nint config, int[] attributes);
    [LibraryImport(Egl)] private static partial int eglMakeCurrent(nint display, nint draw, nint read, nint context);
    [LibraryImport(Egl, StringMarshalling = StringMarshalling.Utf8)] private static partial nint eglGetProcAddress(string name);
    [LibraryImport(Egl)] private static partial int eglSwapInterval(nint display, int interval);
    [LibraryImport(Egl)] private static partial int eglSwapBuffers(nint display, nint surface);
    [LibraryImport(Egl)] private static partial int eglDestroySurface(nint display, nint surface);
    [LibraryImport(Egl)] private static partial int eglDestroyContext(nint display, nint context);
    [LibraryImport(Egl)] private static partial int eglTerminate(nint display);
    [LibraryImport(Egl)] private static partial int eglGetError();
}
