namespace Salix.Tests;

/// <summary>Graphics backend double that records resize and present calls and exposes a fake rendering device.</summary>
internal sealed class FakeGraphicsBackend : IGraphicsBackend
{
    private readonly HostJournal _journal;

    public FakeGraphicsBackend(HostJournal journal) => _journal = journal;

    public FakeRenderingDeviceBackend DeviceBackend { get; } = new();

    public RenderingDevice? Device { get; private set; }

    public IPlatformWindow? InitializedWindow { get; private set; }

    public GraphicsOptions? InitializedWith { get; private set; }

    public List<(int Width, int Height)> Resizes { get; } = [];

    public List<VerticalSyncMode> Presents { get; } = [];

    public Action? PresentAction { get; set; }

    public bool IsDisposed { get; private set; }

    public Exception? InitializeFailure { get; set; }

    public Exception? DisposeFailure { get; set; }

    public string Name => "FakeGraphics";

    public RenderingDevice Initialize(IPlatformWindow window, in GraphicsOptions options)
    {
        InitializedWindow = window;
        InitializedWith = options;
        _journal.Record("graphics.Initialize");
        if (InitializeFailure is not null) throw InitializeFailure;
        Device = new RenderingDevice(DeviceBackend);
        return Device;
    }

    public void ResizeBackbuffer(int width, int height)
    {
        Resizes.Add((width, height));
        _journal.Record($"graphics.ResizeBackbuffer({width}x{height})");
    }

    public void Present(VerticalSyncMode verticalSync)
    {
        Presents.Add(verticalSync);
        _journal.Record("graphics.Present");
        PresentAction?.Invoke();
    }

    public void Dispose()
    {
        IsDisposed = true;
        _journal.Record("graphics.Dispose");
        if (DisposeFailure is not null) throw DisposeFailure;
    }
}
