namespace Salix;

/// <summary>Platform backend: windows, the message pump, and native graphics context capabilities.</summary>
public interface IPlatformBackend : IDisposable
{
    string Name { get; }

    void Initialize();

    IPlatformWindow CreateWindow(in WindowOptions options);

    /// <summary>Pumps and dispatches every pending platform message of the calling thread without blocking.</summary>
    void PumpEvents(IPlatformEventSink eventSink);
}
