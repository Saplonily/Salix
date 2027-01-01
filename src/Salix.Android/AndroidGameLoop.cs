using Android.Views;
using Salix.Graphics.OpenGLES30;
using Salix.Platform.Android;

namespace Salix.Android;

internal sealed class AndroidGameLoop : Java.Lang.Object, Choreographer.IFrameCallback
{
    private readonly Func<Game> _createGame;
    private readonly Action<SalixApplicationBuilder>? _configure;
    private readonly Action<Exception?> _onStopped;
    private readonly Action _tick;
    private readonly AndroidGameSession _session;
    private Choreographer? _choreographer;
    private Surface? _surface;
    private int _width;
    private int _height;
    private float _density;
    private bool _focused;
    private bool _scheduled;
    private bool _stopped;
    private long _frameNanos;
    private AndroidPlatformBackend? _platform;

    internal AndroidGameLoop(Func<Game> createGame, Action<SalixApplicationBuilder>? configure, Action<Exception?> onStopped)
    {
        _createGame = createGame;
        _configure = configure;
        _onStopped = onStopped;
        _session = new AndroidGameSession(Start);
        _tick = () => _session.Tick(_frameNanos);
    }

    private SalixApplication Start()
    {
        SalixApplicationBuilder builder = SalixApplicationBuilder.Create();
        _configure?.Invoke(builder);
        _platform = new AndroidPlatformBackend(_surface!, _width, _height, _density, _focused);
        SalixApplication application = builder.UsePlatform(_platform).UseGraphics(new OpenGLES30GraphicsBackend()).Build();
        application.Start(_createGame());
        return application;
    }

    internal void Resume() => _session.SetResumed(true);

    internal void Pause()
    {
        _platform?.DiscardPendingInput();
        _session.SetResumed(false);
    }

    internal void SurfaceChanged(Surface surface, int width, int height, float density)
    {
        _surface = surface;
        _width = width;
        _height = height;
        _density = density;
        _platform?.SurfaceChanged(surface, width, height, density);
        _session.SetSurfaceAvailable(true);
    }

    internal void SurfaceDestroyed()
    {
        _surface = null;
        _session.SetSurfaceAvailable(false);
        _platform?.DetachSurface();
    }

    internal void SetFocus(bool focused)
    {
        _focused = focused;
        _platform?.SetFocus(focused);
        _session.ResetPacing();
    }

    internal void Key(KeyCode key, bool down, bool repeat, int unicodeChar, double? timestamp)
    {
        if (_session.CanRun) _platform?.QueueKey(key, down, repeat, unicodeChar, timestamp);
    }

    internal void Touch(ReadOnlySpan<TouchSample> samples)
    {
        if (!_session.CanRun || _platform is null) return;
        foreach (ref readonly TouchSample sample in samples)
        {
            _platform.QueueTouch(sample.Kind, sample.Id, sample.X, sample.Y, sample.Tool, sample.Pressure, sample.Timestamp);
        }
    }

    internal void RequestExit()
    {
        _session.RequestExit();
        Shutdown();
        _onStopped(null);
    }

    internal void Shutdown()
    {
        _stopped = true;
        CancelFrame();
        _session.Dispose();
        _platform = null;
        _surface = null;
    }

    internal void Dispatch(Action action)
    {
        if (_stopped) return;
        try
        {
            try
            {
                action();
            }
            catch (SalixBackendException) when (_platform?.ContextLost == true)
            {
                // Tick already tears down a failed session. Attachment failures happen outside Tick.
                _platform = null;
                _session.ReleaseContext();
                _session.SetSurfaceAvailable(_surface is not null);
            }
            if (_stopped) return;
            if (_session.ExitRequested) RequestExit();
            else if (!_session.CanRun) CancelFrame();
            else if (!_scheduled)
            {
                _choreographer ??= Choreographer.Instance!;
                _choreographer.PostFrameCallback(this);
                _scheduled = true;
            }
        }
        catch (Exception error)
        {
            try { Shutdown(); }
            catch (Exception cleanup) { error = new AggregateException(error, cleanup); }
            _onStopped(error);
        }
    }

    public void DoFrame(long frameTimeNanos)
    {
        _scheduled = false;
        _frameNanos = frameTimeNanos;
        Dispatch(_tick);
    }

    private void CancelFrame()
    {
        if (_scheduled) _choreographer!.RemoveFrameCallback(this);
        _scheduled = false;
    }
}
