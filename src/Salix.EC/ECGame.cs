namespace Salix.EC;

/// <summary>Drives one scene for all fixed steps, the update and the optional render of a host frame.</summary>
public abstract class ECGame : Game
{
    private Scene? _current;
    private Scene? _next;
    private bool _frameStarted;

    public Scene Scene => _current ?? throw new InvalidOperationException(SR.SceneNotRunning);

    /// <summary>Loads game resources and returns the initial scene.</summary>
    protected abstract Scene LoadScene();

    /// <summary>Releases game resources after the active and pending scenes have been disposed.</summary>
    protected virtual void UnloadContent() { }

    /// <summary>Requests a replacement at the start of the next frame. The old scene ends permanently.</summary>
    public void ChangeScene(Scene scene)
    {
        ArgumentNullException.ThrowIfNull(scene);
        scene.RequireAvailable();
        if (_next is not null)
        {
            throw new InvalidOperationException(SR.SceneBusy);
        }

        _next = scene;
        if (!_frameStarted && _current is not null)
        {
            DiscardPendingFixedInput();
        }
    }

    protected sealed override void OnLoad()
    {
        Scene initial = LoadScene();
        initial.RequireAvailable();
        _current = initial;
        initial.Begin(this);
    }

    private void BeginFrame()
    {
        // The host may run zero or multiple fixed steps and may omit rendering entirely.
        if (_frameStarted)
        {
            return;
        }

        _frameStarted = true;
        if (_next is not null)
        {
            _next.RequireAvailable();
            Scene.Dispose();
            _current = _next;
            _next = null;
            _current.Begin(this);
        }
    }

    protected sealed override void OnFixedUpdate(in FrameTime frameTime)
    {
        BeginFrame();
        Scene.FixedUpdate(new UpdateContext(frameTime.DeltaSeconds, FixedInput));
    }

    protected sealed override void OnUpdate(in FrameTime frameTime)
    {
        BeginFrame();
        Scene.Update(new UpdateContext(frameTime.DeltaSeconds, FrameInput));
        _frameStarted = false;

        // Keep the current step's borrowed input intact, but cut off old events before the next pump.
        if (_next is not null)
        {
            DiscardPendingFixedInput();
        }
    }

    protected sealed override void OnRender(in FrameTime frameTime) => Scene.Render(frameTime);
    protected sealed override void OnResize(int width, int height) => Scene.Resize(width, height);

    protected sealed override void OnUnload()
    {
        try
        {
            try
            {
                _current?.Dispose();
            }
            finally
            {
                _next?.Dispose();
            }
        }
        finally
        {
            _current = null;
            _next = null;
            _frameStarted = false;
            UnloadContent();
        }
    }
}
