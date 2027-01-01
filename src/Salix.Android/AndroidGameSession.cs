namespace Salix.Android;

internal sealed class AndroidGameSession : IDisposable
{
    private sealed class SessionNavigation : IBackNavigation
    {
        public Action? Handler { get; set; }
    }

    private readonly Func<SalixApplication> _start;
    private SalixApplication? _application;
    private bool _resumed;
    private bool _hasSurface;
    private long? _lastFrameNanos;
    private double _nextFrameNanos;

    internal AndroidGameSession(Func<SalixApplication> start) => _start = start;

    internal bool IsFocused { get; set; }
    internal IBackNavigation Navigation { get; private set; } = new SessionNavigation();
    internal IBackNavigation? BackTarget => CanRun && IsFocused && Navigation.Handler is not null ? Navigation : null;

    internal void HandleBack(IBackNavigation target)
    {
        // A queued UI callback must not cross a session replacement.
        if (target == BackTarget)
            _application!.SynchronizationContext.Send(static state => ((Action)state!).Invoke(), target.Handler);
    }

    internal bool CanRun => _resumed && _hasSurface;
    internal bool ExitRequested => _application?.ExitRequested == true;

    internal void SetResumed(bool resumed)
    {
        _resumed = resumed;
        UpdateActivity();
    }

    internal void SetSurfaceAvailable(bool available)
    {
        _hasSurface = available;
        UpdateActivity();
    }

    private void UpdateActivity()
    {
        if (_application is null) return;
        if (CanRun)
        {
            _application.Resume();
        }
        else
        {
            ResetClock();
            _application.Suspend();
        }
    }

    internal void ResetPacing() => _nextFrameNanos = 0;

    private void ResetClock()
    {
        _lastFrameNanos = null;
        ResetPacing();
    }

    internal void Tick(long frameNanos)
    {
        if (!CanRun || frameNanos < _nextFrameNanos) return;
        _application ??= _start();
        double delta = (frameNanos - (_lastFrameNanos ?? frameNanos)) * 1e-9;
        if (!_application.Tick(delta)) return;
        _lastFrameNanos = frameNanos;
        double limit = _application.FrameRateLimit;
        if (limit > 0)
        {
            // Accumulate deadlines rather than rounding each interval to whole display frames.
            double period = 1e9 / limit;
            if (_nextFrameNanos == 0 || _nextFrameNanos + period <= frameNanos)
            {
                _nextFrameNanos = frameNanos;
            }
            _nextFrameNanos += period;
        }
        else
        {
            _nextFrameNanos = 0;
        }
    }

    internal void RequestExit() => _application?.RequestExit();

    internal void ReleaseContext()
    {
        SalixApplication? application = _application;
        _application = null;
        Navigation = new SessionNavigation();
        ResetClock();
        application?.Dispose();
    }

    public void Dispose() => ReleaseContext();
}
