using System.Diagnostics;
using System.Runtime.InteropServices.JavaScript;

namespace Salix.Platform.Browser;

/// <summary>Owns DOM subscriptions for a borrowed canvas on the browser's main thread.</summary>
public sealed partial class BrowserPlatformBackend : IPlatformBackend
{
    private const string Module = "Salix.Platform.Browser";
    private readonly BrowserWindow _window;
    private readonly JSObject _connection;
    private readonly double _timeOrigin;
    private bool _initialized;
    private bool _created;
    private bool _visible;
    private bool _pendingResize;
    private bool _disposed;

    private BrowserPlatformBackend(string canvasId)
    {
        _window = new BrowserWindow(canvasId);
        _timeOrigin = Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency - Now() * 0.001;
        _connection = Attach(canvasId, Resize, SetState) ?? throw new SalixBackendException(SR.CanvasRequired(canvasId));
    }

    /// <summary>Attaches to an existing HTML canvas identified by its element ID.</summary>
    public static async Task<BrowserPlatformBackend> CreateAsync(string canvasId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(canvasId);
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            using JSObject document = JSHost.GlobalThis.GetPropertyAsJSObject("document")!;
            Uri url = new(new Uri(document.GetPropertyAsString("baseURI")!), "_content/Salix.Platform.Browser/salix-platform.js");
            await JSHost.ImportAsync(Module, url.AbsoluteUri, cancellationToken);
            return new BrowserPlatformBackend(canvasId);
        }
        catch (JSException error)
        {
            throw new SalixBackendException(SR.AttachFailed(canvasId, error.Message), error);
        }
    }

    public string Name => "Browser";
    public bool CanRun => _visible && !_window.IsMinimized && !IsClosing;
    public bool IsClosing => _window.IsClosing;

    /// <summary>Signals canvas availability, focus, visibility or page lifetime changes even when no frames are scheduled.</summary>
    public event Action? StateChanged;

    public void Initialize()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _initialized = true;
    }

    public IPlatformWindow CreateWindow(in WindowOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!_initialized) throw new InvalidOperationException(SR.InitializeRequired);
        if (_created) throw new InvalidOperationException(SR.SingleWindowOnly);
        _window.Title = options.Title;
        _created = true;
        return _window;
    }

    private void Resize(int width, int height, double scale)
    {
        bool wasMinimized = _window.IsMinimized;
        bool changed = width != _window.ClientWidth || height != _window.ClientHeight;
        _window.ClientWidth = width;
        _window.ClientHeight = height;
        _window.DpiScale = (float)scale;
        if (_created && changed) _pendingResize = !_window.IsMinimized;
        if (wasMinimized != _window.IsMinimized) StateChanged?.Invoke();
    }

    private void SetState(bool visible, bool focused, bool closing)
    {
        _visible = visible;
        _window.IsFocused = focused;
        _window.IsClosing = closing;
        StateChanged?.Invoke();
    }

    public void PumpEvents(IPlatformEventSink eventSink)
    {
        ArgumentNullException.ThrowIfNull(eventSink);
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_pendingResize)
        {
            _pendingResize = false;
            eventSink.OnWindowResized(_window.ClientWidth, _window.ClientHeight);
        }

        Span<double> buffer = stackalloc double[64 * BrowserInput.Stride];
        int length;
        do
        {
            length = ReadEvents(_connection, buffer);
            BrowserInput.Dispatch(buffer[..length], eventSink, _timeOrigin);
        } while (length == buffer.Length);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        StateChanged = null;
        _window.Dispose();
        using (_connection)
        {
            Detach(_connection);
        }
    }

    [JSImport("attach", Module)]
    private static partial JSObject? Attach(string canvasId,
        [JSMarshalAs<JSType.Function<JSType.Number, JSType.Number, JSType.Number>>] Action<int, int, double> resize,
        [JSMarshalAs<JSType.Function<JSType.Boolean, JSType.Boolean, JSType.Boolean>>] Action<bool, bool, bool> state);

    [JSImport("readEvents", Module)]
    private static partial int ReadEvents(JSObject connection, [JSMarshalAs<JSType.MemoryView>] Span<double> buffer);

    [JSImport("detach", Module)]
    private static partial void Detach(JSObject connection);

    [JSImport("globalThis.performance.now")]
    private static partial double Now();
}
