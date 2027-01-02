namespace Salix.Browser;

internal sealed class BrowserGameSession
{
    private readonly SalixApplication _application;
    private readonly Game _game;
    private bool _started;
    private double? _previous;
    private double? _deadline;

    internal BrowserGameSession(SalixApplication application, Game game)
    {
        _application = application;
        _game = game;
    }

    internal void ResetPacing() => _deadline = null;

    internal void Suspend()
    {
        _previous = null;
        ResetPacing();
        if (_started) _application.Suspend();
    }

    internal bool Frame(double milliseconds)
    {
        if (_application.ExitRequested) return false;
        if (milliseconds < _deadline) return true;
        if (!_started)
        {
            _application.Start(_game);
            _started = true;
        }
        else if (_application.IsSuspended)
        {
            _application.Resume();
        }

        double elapsed = milliseconds - (_previous ?? milliseconds);
        if (!_application.Tick(elapsed * 0.001)) return false;
        _previous = milliseconds;
        double limit = _application.FrameRateLimit;
        if (limit > 0)
        {
            // Advance the deadline rather than rounding every period up to a display interval.
            double period = 1000 / limit;
            if (_deadline is null || _deadline + period <= milliseconds) _deadline = milliseconds;
            _deadline += period;
        }
        else
        {
            ResetPacing();
        }
        return true;
    }
}
