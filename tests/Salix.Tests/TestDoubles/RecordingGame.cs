namespace Salix.Tests;

/// <summary>
/// Game application double. It records every callback with its <see cref="FrameTime"/> and lets a test attach a
/// callback to observe or fail inside a lifecycle stage.
/// </summary>
internal sealed class RecordingGame : IGameApplication
{
    private readonly HostJournal _journal;

    public RecordingGame(HostJournal journal) => _journal = journal;

    public SalixContext? Context { get; private set; }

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

    public Action<SalixContext>? UnloadAction { get; set; }

    public void OnLoad(SalixContext context)
    {
        Context = context;
        _journal.Record("game.OnLoad");
        LoadAction?.Invoke(context);
    }

    public void OnFixedUpdate(SalixContext context, in FrameTime frameTime)
    {
        FixedUpdates.Add(frameTime);
        _journal.Record("game.OnFixedUpdate");
        FixedUpdateAction?.Invoke(frameTime);
    }

    public void OnUpdate(SalixContext context, in FrameTime frameTime)
    {
        Updates.Add(frameTime);
        _journal.Record("game.OnUpdate");
        UpdateAction?.Invoke(context, frameTime);
    }

    public void OnRender(SalixContext context, in FrameTime frameTime)
    {
        Renders.Add(frameTime);
        _journal.Record("game.OnRender");
        RenderAction?.Invoke(context, frameTime);
    }

    public void OnResize(SalixContext context, int width, int height)
    {
        Resizes.Add((width, height));
        _journal.Record($"game.OnResize({width}x{height})");
        ResizeAction?.Invoke(context, width, height);
    }

    public void OnUnload(SalixContext context)
    {
        UnloadCount++;
        _journal.Record("game.OnUnload");
        UnloadAction?.Invoke(context);
    }
}
