namespace Salix.Tests;

/// <summary>
/// Game application double. It records every callback with its <see cref="FrameTime"/> and lets a test attach a
/// callback to observe or fail inside a lifecycle stage.
/// </summary>
internal sealed class RecordingGame : Game
{
    private readonly HostJournal _journal;

    public RecordingGame(HostJournal journal) => _journal = journal;

    public int UnloadCount { get; private set; }

    public List<FrameTime> FixedUpdates { get; } = [];

    public List<FrameTime> Updates { get; } = [];

    public List<FrameTime> Renders { get; } = [];

    public List<(int Width, int Height)> Resizes { get; } = [];

    public Action<SalixContext>? LoadAction { get; set; }

    public Action<FrameTime>? FixedUpdateAction { get; set; }

    public Action<SalixContext, FrameTime>? UpdateAction { get; set; }

    public Action<SalixContext, FrameTime>? RenderAction { get; set; }

    public Action<SalixContext, int, int>? ResizeAction { get; set; }

    public Action? SuspendAction { get; set; }

    public Action? ResumeAction { get; set; }

    public Action<SalixContext>? UnloadAction { get; set; }

    protected override void OnLoad()
    {
        _journal.Record("game.OnLoad");
        LoadAction?.Invoke(Context);
    }

    protected override void OnFixedUpdate(in FrameTime frameTime)
    {
        FixedUpdates.Add(frameTime);
        _journal.Record("game.OnFixedUpdate");
        FixedUpdateAction?.Invoke(frameTime);
    }

    protected override void OnUpdate(in FrameTime frameTime)
    {
        Updates.Add(frameTime);
        _journal.Record("game.OnUpdate");
        UpdateAction?.Invoke(Context, frameTime);
    }

    protected override void OnRender(in FrameTime frameTime)
    {
        Renders.Add(frameTime);
        _journal.Record("game.OnRender");
        RenderAction?.Invoke(Context, frameTime);
    }

    protected override void OnResize(int width, int height)
    {
        Resizes.Add((width, height));
        _journal.Record($"game.OnResize({width}x{height})");
        ResizeAction?.Invoke(Context, width, height);
    }

    protected override void OnSuspend()
    {
        _journal.Record("game.OnSuspend");
        SuspendAction?.Invoke();
    }

    protected override void OnResume()
    {
        _journal.Record("game.OnResume");
        ResumeAction?.Invoke();
    }

    protected override void OnUnload()
    {
        UnloadCount++;
        _journal.Record("game.OnUnload");
        UnloadAction?.Invoke(Context);
    }
}
