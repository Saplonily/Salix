using Salix.Android;

namespace Salix.Tests;

[TestClass]
public sealed class AndroidGameSessionTests
{
    [TestMethod]
    public void ActivityAndSurface_MustBothBeReadyAndResumeTheSameGameWithoutBackgroundTime()
    {
        HostHarness host = new();
        using AndroidGameSession session = new(() => Start(host));
        session.SetResumed(true);
        session.Tick(0);
        Assert.IsEmpty(host.Game.Updates);

        session.SetSurfaceAvailable(true);
        session.Tick(10_000_000);
        session.Tick(30_000_000);
        session.SetResumed(false);
        session.SetSurfaceAvailable(false);
        session.SetResumed(true);
        session.Tick(1_000_000_000);
        session.SetSurfaceAvailable(true);
        session.Tick(2_000_000_000);
        session.SetSurfaceAvailable(false);
        session.SetSurfaceAvailable(true);
        session.Tick(3_000_000_000);

        Assert.AreEqual(1, host.Journal.Count("game.OnLoad"));
        Assert.AreEqual(2, host.Journal.Count("game.OnSuspend"));
        Assert.AreEqual(2, host.Journal.Count("game.OnResume"));
        Assert.HasCount(4, host.Game.Updates);
        Assert.AreEqual(0.02, host.Game.Updates[^1].TotalSeconds, 1e-9);
        Assert.AreEqual(0, host.Game.Updates[^1].DeltaSeconds);
        Assert.AreEqual(3UL, host.Game.Updates[^1].FrameCount);
    }

    [TestMethod]
    public void ContextLoss_UnloadsAndStartsAFreshSessionOnlyWhenReady()
    {
        HostHarness first = new(), second = new();
        Queue<HostHarness> hosts = new([first, second]);
        using AndroidGameSession session = new(() => Start(hosts.Dequeue()));
        session.SetSurfaceAvailable(true);
        session.SetResumed(true);
        session.Tick(0);
        session.SetSurfaceAvailable(false);
        session.ReleaseContext();
        session.Tick(1_000_000_000);
        Assert.AreEqual(1, first.Game.UnloadCount);
        Assert.IsEmpty(second.Game.Updates);

        session.SetSurfaceAvailable(true);
        session.Tick(2_000_000_000);
        Assert.HasCount(1, second.Game.Updates);
        Assert.AreEqual(0UL, second.Game.Updates[0].FrameCount);
        Assert.AreEqual(0, second.Game.Updates[0].DeltaSeconds);
        session.SetResumed(false);
        session.RequestExit();
        Assert.IsTrue(session.ExitRequested);
    }

    [TestMethod]
    public void FrameLimit_SkipsDisplayPulsesWithoutDroppingElapsedTimeOrDelayingResume()
    {
        HostHarness host = new() { VerticalSync = VerticalSyncMode.Off, TargetFrameRate = 30 };
        using AndroidGameSession session = new(() => Start(host));
        session.SetResumed(true);
        session.SetSurfaceAvailable(true);
        for (int i = 0; i < 11; i++) session.Tick(i * 10_000_000L);
        Assert.HasCount(4, host.Game.Updates);
        Assert.AreEqual(0.1, host.Game.Updates[^1].TotalSeconds, 1e-9);

        session.SetResumed(false);
        session.SetResumed(true);
        session.Tick(110_000_000);
        Assert.HasCount(5, host.Game.Updates);
        Assert.AreEqual(0, host.Game.Updates[^1].DeltaSeconds);
    }

    [TestMethod]
    public void Back_RequiresAnActiveFocusedGameAndStopsWhenTheHandlerIsRemoved()
    {
        HostHarness host = new();
        using AndroidGameSession session = new(() => Start(host));
        session.SetSurfaceAvailable(true);
        session.SetResumed(true);
        session.IsFocused = true;
        session.Tick(0);
        Assert.IsNull(session.BackTarget);

        int handled = 0;
        session.Navigation.Handler = () =>
        {
            handled++;
            session.Navigation.Handler = null;
        };
        IBackNavigation target = session.BackTarget!;
        session.IsFocused = false;
        session.HandleBack(target);
        session.IsFocused = true;
        session.SetResumed(false);
        session.HandleBack(target);
        session.SetSurfaceAvailable(false);
        session.SetResumed(true);
        session.HandleBack(target);
        Assert.AreEqual(0, handled);

        session.SetSurfaceAvailable(true);
        session.HandleBack(session.BackTarget!);
        Assert.IsNull(session.BackTarget);
        session.HandleBack(target);
        Assert.AreEqual(1, handled);
    }

    [TestMethod]
    public void Back_PostsThroughTheGameContextWithoutReplacingTheHostContext()
    {
        HostHarness host = new();
        using AndroidGameSession session = new(() => Start(host));
        session.SetSurfaceAvailable(true);
        session.SetResumed(true);
        session.IsFocused = true;
        session.Tick(0);
        SynchronizationContext? driver = SynchronizationContext.Current;
        bool resumed = false;
        session.Navigation.Handler = () => SynchronizationContext.Current!.Post(_ => resumed = true, null);
        session.HandleBack(session.BackTarget!);
        Assert.AreSame(driver, SynchronizationContext.Current);
        Assert.IsFalse(resumed);
        session.Tick(1);
        Assert.IsTrue(resumed);
    }

    [TestMethod]
    public void Back_QueuedForALostContextDoesNotNavigateTheNewGame()
    {
        using AndroidGameSession session = new(() => Start(new HostHarness()));
        session.SetSurfaceAvailable(true);
        session.SetResumed(true);
        session.IsFocused = true;
        session.Tick(0);
        session.Navigation.Handler = () => Assert.Fail("The previous game was unloaded.");
        IBackNavigation previous = session.BackTarget!;
        session.ReleaseContext();
        session.Tick(1);
        Assert.IsNull(session.BackTarget);
        session.Navigation.Handler = session.RequestExit;
        session.HandleBack(previous);
        Assert.IsFalse(session.ExitRequested);
        session.HandleBack(session.BackTarget!);
        Assert.IsTrue(session.ExitRequested);
    }

    private static SalixApplication Start(HostHarness host)
    {
        SalixApplication app = host.Build();
        app.Start(host.Game);
        return app;
    }
}
