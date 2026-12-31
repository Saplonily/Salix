namespace Salix.Tests;

/// <summary>
/// Boots a <see cref="SalixApplication"/> on fake platform and graphics backends and runs it for a bounded number of
/// main-loop iterations. The window closes after the requested frames, so a test never depends on a real window.
/// </summary>
internal sealed class HostHarness
{
    public HostJournal Journal { get; } = new();

    public FakePlatformBackend Platform { get; }

    public FakeGraphicsBackend Graphics { get; }

    public RecordingGame Game { get; }

    public HostHarness()
    {
        Platform = new FakePlatformBackend(Journal);
        Graphics = new FakeGraphicsBackend(Journal);
        Game = new RecordingGame(Journal);
    }

    public bool StartVisible { get; set; }

    public VerticalSyncMode VerticalSync { get; set; } = VerticalSyncMode.On;

    public double? FixedUpdateRate { get; set; }

    public int MaximumFixedStepsPerFrame { get; set; } = 8;

    public double TargetFrameRate { get; set; }

    public double MaximumDeltaTime { get; set; } = 0.25;

    public UnfocusedThrottleMode UnfocusedMode { get; set; }

    public double UnfocusedFrameRate { get; set; } = 15.0;

    public Action<WindowOptions>? ConfigureWindow { get; set; }

    public Action<GraphicsOptions>? ConfigureGraphics { get; set; }

    public SalixApplication Build()
        => SalixApplicationBuilder.Create()
            .UsePlatform(Platform)
            .UseGraphics(Graphics)
            .ConfigureWindow(options =>
            {
                options.StartVisible = StartVisible;
                ConfigureWindow?.Invoke(options);
            })
            .ConfigureGraphics(options =>
            {
                options.VerticalSync = VerticalSync;
                ConfigureGraphics?.Invoke(options);
            })
            .ConfigureLoop(options =>
            {
                if (FixedUpdateRate is double rate)
                {
                    options.FixedUpdateRate = rate;
                }

                options.MaximumFixedStepsPerFrame = MaximumFixedStepsPerFrame;
                options.TargetFrameRate = TargetFrameRate;
                options.MaximumDeltaTime = MaximumDeltaTime;
                options.UnfocusedMode = UnfocusedMode;
                options.UnfocusedFrameRate = UnfocusedFrameRate;
            })
            .Build();

    /// <summary>
    /// Runs <paramref name="frames"/> complete iterations. <paramref name="pump"/> receives the event sink and the
    /// zero-based frame index before that frame's update, which is where a test dispatches platform events.
    /// </summary>
    public SalixApplication Run(int frames, Action<IPlatformEventSink, int>? pump = null, Game? game = null)
    {
        SalixApplication application = Build();
        int pumped = 0;

        Platform.Pump = eventSink =>
        {
            if (pumped >= frames)
            {
                Platform.Window.IsClosing = true;
                return;
            }

            pump?.Invoke(eventSink, pumped);
            pumped++;
        };

        application.Run(game ?? Game);
        return application;
    }

    public void Tick(int frames, double deltaSeconds, Action<IPlatformEventSink, int>? pump = null, Game? game = null)
    {
        using SalixApplication application = Build();
        int pumped = 0;
        Platform.Pump = sink => pump?.Invoke(sink, pumped++);
        application.Start(game ?? Game);
        for (int i = 0; i < frames; i++)
        {
            if (!application.Tick(deltaSeconds)) break;
        }
    }
}
