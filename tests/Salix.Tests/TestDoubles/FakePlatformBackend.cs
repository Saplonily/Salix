namespace Salix.Tests;

/// <summary>Platform backend double. <see cref="Pump"/> runs once per main-loop iteration and dispatches events to the host.</summary>
internal sealed class FakePlatformBackend : IPlatformBackend
{
    private readonly HostJournal _journal;

    public FakePlatformBackend(HostJournal journal)
    {
        _journal = journal;
        Window = new FakePlatformWindow(journal);
    }

    public FakePlatformWindow Window { get; }

    public WindowOptions? CreatedWith { get; private set; }

    public bool IsInitialized { get; private set; }

    public bool IsDisposed { get; private set; }

    public Action<IPlatformEventSink>? Pump { get; set; }

    public string Name => "FakePlatform";

    public void Initialize()
    {
        IsInitialized = true;
        _journal.Record("platform.Initialize");
    }

    public IPlatformWindow CreateWindow(in WindowOptions options)
    {
        CreatedWith = options;
        Window.Title = options.Title;
        Window.TrySetMode(options.Mode);
        _journal.Record("platform.CreateWindow");
        return Window;
    }

    public void PumpEvents(IPlatformEventSink eventSink) => Pump?.Invoke(eventSink);

    public void Dispose()
    {
        IsDisposed = true;
        _journal.Record("platform.Dispose");
    }
}
