namespace Salix;

/// <summary>Game logic driven by one <see cref="SalixApplication"/> at a time.</summary>
public abstract class Game
{
    private SalixContext? _context;

    /// <summary>Available from the start of <see cref="OnLoad"/> through the end of <see cref="OnUnload"/>.</summary>
    public SalixContext Context => _context ?? throw new InvalidOperationException(SR.GameNotBound);

    public IPlatformWindow Window => Context.Window;
    public RenderingDevice RenderingDevice => Context.RenderingDevice;
    public Input Input => Context.Input;
    public InputContext FrameInput => Context.FrameInput;
    public InputContext FixedInput => Context.FixedInput;

    /// <summary>Requests an exit without interrupting the current frame.</summary>
    public void Exit() => Context.Exit();

    /// <inheritdoc cref="SalixContext.DiscardPendingFixedInput"/>
    public void DiscardPendingFixedInput() => Context.DiscardPendingFixedInput();

    protected virtual void OnLoad() { }
    protected virtual void OnFixedUpdate(in FrameTime frameTime) { }
    protected virtual void OnUpdate(in FrameTime frameTime) { }
    protected virtual void OnRender(in FrameTime frameTime) { }
    protected virtual void OnResize(int width, int height) { }
    protected virtual void OnSuspend() { }
    protected virtual void OnResume() { }

    /// <summary>Releases game resources before the device and window, even if loading failed.</summary>
    protected virtual void OnUnload() { }

    internal void Bind(SalixContext context)
    {
        if (Interlocked.CompareExchange(ref _context, context, null) is not null)
        {
            throw new InvalidOperationException(SR.GameAlreadyBound);
        }
    }

    internal void InvokeLoad() => OnLoad();
    internal void InvokeFixedUpdate(in FrameTime time) => OnFixedUpdate(time);
    internal void InvokeUpdate(in FrameTime time) => OnUpdate(time);
    internal void InvokeRender(in FrameTime time) => OnRender(time);
    internal void InvokeResize(int width, int height) => OnResize(width, height);
    internal void InvokeSuspend() => OnSuspend();
    internal void InvokeResume() => OnResume();

    internal void InvokeUnload()
    {
        try
        {
            OnUnload();
        }
        finally
        {
            _context = null;
        }
    }
}
