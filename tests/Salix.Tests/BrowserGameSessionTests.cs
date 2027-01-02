using Salix.Browser;

namespace Salix.Tests;

[TestClass]
public sealed class BrowserGameSessionTests
{
    [TestMethod]
    public void FirstVisibleFrameLoadsOnceAndResumeExcludesBackgroundTime()
    {
        HostHarness host = new() { FixedUpdateRate = 50 };
        using SalixApplication application = host.Build();
        BrowserGameSession session = new(application, host.Game);
        session.Suspend();
        Assert.IsFalse(application.IsRunning);
        session.Frame(1200);
        session.Frame(1215);
        session.Suspend();
        session.Suspend();
        session.Frame(90000);
        session.Frame(90006);

        Assert.AreEqual(1, host.Journal.Count("game.OnLoad"));
        Assert.AreEqual(1, host.Journal.Count("game.OnSuspend"));
        Assert.AreEqual(1, host.Journal.Count("game.OnResume"));
        Assert.AreEqual(0, host.Game.Updates[0].DeltaSeconds);
        Assert.AreEqual(0, host.Game.Updates[2].DeltaSeconds);
        Assert.AreEqual(2UL, host.Game.Updates[2].FrameCount);
        Assert.HasCount(1, host.Game.FixedUpdates);
    }

    [TestMethod]
    public void FrameLimitKeepsElapsedTimeAcrossSkippedPulsesAndResetsOnResume()
    {
        HostHarness host = new() { VerticalSync = VerticalSyncMode.Off, TargetFrameRate = 30 };
        using SalixApplication application = host.Build();
        BrowserGameSession session = new(application, host.Game);
        for (int i = 0; i <= 10; i++) session.Frame(i * 10);
        Assert.HasCount(4, host.Game.Updates);
        Assert.AreEqual(0.1, host.Game.Updates[^1].TotalSeconds, 1e-9);

        session.Suspend();
        session.Frame(110);
        Assert.HasCount(5, host.Game.Updates);
        Assert.AreEqual(0, host.Game.Updates[^1].DeltaSeconds);
    }

    [TestMethod]
    public void ExitBetweenPulsesStopsBeforeNextFrameDeadline()
    {
        HostHarness host = new() { VerticalSync = VerticalSyncMode.Off, TargetFrameRate = 10 };
        using SalixApplication application = host.Build();
        BrowserGameSession session = new(application, host.Game);
        Assert.IsTrue(session.Frame(60));
        application.RequestExit();
        Assert.IsFalse(session.Frame(65));
        Assert.HasCount(1, host.Game.Updates);
    }
}
