namespace Salix.EC;

/// <summary>Drives one scene for all fixed steps, the update and the optional render of a host frame.</summary>
public abstract class ECGame : IGameApplication
{
    private Scene? _current;
    private Scene? _next;
    private bool _frameStarted;

    public SalixContext Context { get; private set; } = null!;
    public Scene Scene => _current ?? throw new InvalidOperationException(SR.SceneNotRunning);

    protected abstract Scene Load(SalixContext context);
    protected virtual void Unload(SalixContext context) { }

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
            Context.DiscardPendingFixedInput();
        }
    }

    public void OnLoad(SalixContext context)
    {
        Context = context;
        Scene initial = Load(context);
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

    public void OnFixedUpdate(SalixContext context, in FrameTime frameTime)
    {
        BeginFrame();
        Scene.FixedUpdate(new UpdateContext(frameTime.DeltaSeconds, context.FixedInput));
    }

    public void OnUpdate(SalixContext context, in FrameTime frameTime)
    {
        BeginFrame();
        Scene.Update(new UpdateContext(frameTime.DeltaSeconds, context.FrameInput));
        _frameStarted = false;

        // Keep the current step's borrowed input intact, but cut off old events before the next pump.
        if (_next is not null)
        {
            context.DiscardPendingFixedInput();
        }
    }

    public void OnRender(SalixContext context, in FrameTime frameTime) => Scene.Render(frameTime);
    public void OnResize(SalixContext context, int width, int height) => Scene.Resize(width, height);

    public void OnUnload(SalixContext context)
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
            Unload(context);
        }
    }
}
