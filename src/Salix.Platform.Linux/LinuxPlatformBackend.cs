namespace Salix.Platform.Linux;

/// <summary>
/// Linux platform backend built directly on Xlib and GLX. Windows are X11 surfaces, so the native handle exposes the XID
/// and the <c>Display*</c> connection.
/// </summary>
/// <remarks>
/// Each backend owns one X11 <c>Display*</c> connection and all operations remain on the thread that initialized it.
/// Xlib thread support is initialized once process-wide so independent backend instances can be used by parallel tests.
/// The backend uses the X11 <c>GLX</c> context creation path only; native Wayland, EGL, and headless operation are not
/// supported. From the public contract's point of view the X11 window appears when the OpenGL context is initialized,
/// because the FBConfig and visual must be selected before the window is created. Before that point the native handle and
/// client size are not available; title, size, and visibility requests are recorded and applied on creation. The initial
/// mode is a preference for the first mapping. Subsequent changes are asynchronous EWMH requests to the window manager.
/// </remarks>
public sealed class LinuxPlatformBackend : IPlatformBackend
{
    private X11Runtime? _runtime;
    private LinuxWindow? _window;
    private bool _initialized;
    private bool _disposed;

    public string Name => "Linux";

    public void Initialize()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (_initialized)
        {
            return;
        }

        X11Runtime runtime = new();
        try
        {
            runtime.Initialize();
        }
        catch
        {
            runtime.Dispose();
            throw;
        }
        _runtime = runtime;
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

        _runtime!.EnsureMainThread();

        if (_window is not null)
        {
            throw new InvalidOperationException(SR.SingleWindowOnly);
        }

        _window = new LinuxWindow(_runtime, options);
        return _window;
    }

    public void PumpEvents(IPlatformEventSink eventSink)
    {
        ArgumentNullException.ThrowIfNull(eventSink);
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (!_initialized)
        {
            throw new InvalidOperationException(SR.InitializeRequired);
        }

        _runtime!.EnsureMainThread();

        if (_window is not null)
        {
            _window.PumpEvents(eventSink);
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

        if (_runtime is not null)
        {
            _initialized = false;
            _runtime.Dispose();
            _runtime = null;
        }
    }
}
