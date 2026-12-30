namespace Salix.Platform.Dummy;

/// <summary>
/// Dummy platform backend: creates a virtual window and pumps no events. It backs <c>SALIX_HEADLESS=1</c> runs,
/// where the main loop advances on real time and exits when the application requests it or the window is closed
/// externally through <see cref="DummyPlatformWindow.RequestClose"/>.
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
