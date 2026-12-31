namespace Salix.Platform.Dummy;

/// <summary>
/// Virtual window backend for headless runs. Only explicit client resize requests produce events.
/// </summary>
public sealed class DummyPlatformBackend : IPlatformBackend
{
    private DummyPlatformWindow? _window;
    private bool _initialized;
    private bool _disposed;

    public string Name => "Dummy";

    public void Initialize()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (_initialized)
        {
            return;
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

        _window = new DummyPlatformWindow(options);
        return _window;
    }

    public void PumpEvents(IPlatformEventSink eventSink)
    {
        ArgumentNullException.ThrowIfNull(eventSink);
        ObjectDisposedException.ThrowIf(_disposed, this);
        _window?.PumpEvents(eventSink);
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
        _initialized = false;
    }
}
