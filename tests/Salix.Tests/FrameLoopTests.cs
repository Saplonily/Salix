using System.Diagnostics;

namespace Salix.Tests;

[TestClass]
public sealed class FrameLoopTests
{
    [TestMethod]
    public void Run_RendersOnceAndAdvancesFrameCountPerFrame()
    {
        HostHarness harness = new();

        harness.Run(3);

        Assert.AreEqual(3, harness.Game.Updates.Count);
        Assert.AreEqual(3, harness.Game.Renders.Count);
        Assert.AreEqual(3, harness.Graphics.Presents.Count);

        for (int frame = 0; frame < 3; frame++)
        {
            Assert.AreEqual((ulong)frame, harness.Game.Updates[frame].FrameCount);
            Assert.AreEqual((ulong)frame, harness.Game.Renders[frame].FrameCount);
        }
    }

    [TestMethod]
    public void Run_SkipsRenderWhenClientAreaIsEmpty()
    {
        HostHarness harness = new();
        harness.Platform.Window.ClientWidth = 0;
        harness.Platform.Window.ClientHeight = 0;

        harness.Run(2);

        Assert.AreEqual(2, harness.Game.Updates.Count);
        Assert.AreEqual(0, harness.Game.Renders.Count);
        Assert.AreEqual(0, harness.Graphics.Presents.Count);
        Assert.AreEqual(0UL, harness.Game.Updates[1].FrameCount);
    }

    [TestMethod]
    public void Run_ResumesRenderingWithoutCountingUpdatesDuringAnEmptyClientArea()
    {
        HostHarness harness = new();

        harness.Run(5, (_, frame) => harness.Platform.Window.ClientWidth = frame is 1 or 2 ? 0 : 640);

        CollectionAssert.AreEqual(new ulong[] { 0, 1, 1, 1, 2 }, harness.Game.Updates.Select(time => time.FrameCount).ToArray());
        CollectionAssert.AreEqual(
            new[] { harness.Game.Updates[0], harness.Game.Updates[3], harness.Game.Updates[4] },
            harness.Game.Renders);
        Assert.AreEqual(3, harness.Graphics.Presents.Count);
    }

    [TestMethod]
    public void Run_ClampsDeltaTimeToMaximumDeltaTime()
    {
        HostHarness harness = new() { MaximumDeltaTime = 0.02 };

        harness.Run(3, (_, _) => Thread.Sleep(60));

        foreach (FrameTime time in harness.Game.Updates)
        {
            Assert.AreEqual(0.02, time.DeltaSeconds, 1e-12, "A frame longer than MaximumDeltaTime must be clamped.");
        }
    }

    [TestMethod]
    public void Run_AdvancesTotalTimeByFixedSteps()
    {
        HostHarness harness = new() { FixedUpdateRate = 60.0 };
        List<int> stepsPerFrame = [];
        harness.Game.UpdateAction = (_, _) => stepsPerFrame.Add(harness.Game.FixedUpdates.Count);

        harness.Run(3, (_, _) => Thread.Sleep(40));

        const double step = 1.0 / 60.0;
        Assert.IsGreaterThan(0, harness.Game.FixedUpdates.Count);

        for (int index = 0; index < harness.Game.FixedUpdates.Count; index++)
        {
            FrameTime time = harness.Game.FixedUpdates[index];
            Assert.AreEqual(step, time.DeltaSeconds, 1e-12);
            Assert.AreEqual(index * step, time.TotalSeconds, 1e-9);
            Assert.AreEqual(0.0f, time.InterpolationAlpha);
        }

        Assert.AreEqual(harness.Game.FixedUpdates.Count, stepsPerFrame[^1]);

        int previous = 0;
        foreach (int cumulative in stepsPerFrame)
        {
            Assert.IsGreaterThan(previous, cumulative, "A frame longer than one fixed step must run at least one fixed update.");
            previous = cumulative;
        }
    }

    [TestMethod]
    public void Run_CapsFixedStepsPerFrame()
    {
        HostHarness harness = new() { FixedUpdateRate = 60.0, MaximumFixedStepsPerFrame = 2 };
        List<int> stepsPerFrame = [];
        harness.Game.UpdateAction = (_, _) => stepsPerFrame.Add(harness.Game.FixedUpdates.Count);

        harness.Run(3, (_, _) => Thread.Sleep(100));

        Assert.AreEqual(6, harness.Game.FixedUpdates.Count);
        Assert.AreEqual(3, stepsPerFrame.Count);

        for (int frame = 0; frame < stepsPerFrame.Count; frame++)
        {
            Assert.AreEqual(2 * (frame + 1), stepsPerFrame[frame]);
        }
    }

    [TestMethod]
    public void Run_AdvancesTotalTimeByRealDeltaWithoutFixedRate()
    {
        HostHarness harness = new() { FixedUpdateRate = 0.0 };

        harness.Run(3, (_, _) => Thread.Sleep(10));

        Assert.IsEmpty(harness.Game.FixedUpdates);

        for (int frame = 0; frame < harness.Game.Updates.Count; frame++)
        {
            Assert.AreEqual(0.0f, harness.Game.Updates[frame].InterpolationAlpha);
        }

        for (int frame = 1; frame < harness.Game.Updates.Count; frame++)
        {
            Assert.IsGreaterThan(harness.Game.Updates[frame - 1].TotalSeconds, harness.Game.Updates[frame].TotalSeconds);
        }
    }

    [TestMethod]
    public void Run_KeepsInterpolationAlphaInUnitRange()
    {
        HostHarness harness = new() { FixedUpdateRate = 60.0 };

        harness.Run(4, (_, _) => Thread.Sleep(7));

        foreach (FrameTime time in harness.Game.Updates)
        {
            Assert.IsTrue(time.InterpolationAlpha is >= 0.0f and < 1.0f, $"InterpolationAlpha must stay in [0, 1), got {time.InterpolationAlpha}.");
        }
    }

    [TestMethod]
    public void Run_AppliesFrameRateLimitWhenVerticalSyncIsOff()
    {
        HostHarness harness = new() { TargetFrameRate = 100.0, VerticalSync = VerticalSyncMode.Off };

        Stopwatch watch = Stopwatch.StartNew();
        harness.Run(4);
        watch.Stop();

        Assert.IsGreaterThan(25.0, watch.Elapsed.TotalMilliseconds, "Four frames limited to 100 FPS must take at least three frame intervals.");
    }

    [TestMethod]
    public void Run_IgnoresFrameRateLimitWhenVerticalSyncIsOn()
    {
        HostHarness harness = new() { TargetFrameRate = 1.0, VerticalSync = VerticalSyncMode.On };

        Stopwatch watch = Stopwatch.StartNew();
        harness.Run(3);
        watch.Stop();

        Assert.IsLessThan(1000.0, watch.Elapsed.TotalMilliseconds, "The software frame limiter must not run while vertical sync is on.");
    }

    [TestMethod]
    public void Run_PausesLoopWhileWindowIsMinimized()
    {
        HostHarness harness = new();

        harness.Run(4, (_, frame) => harness.Platform.Window.IsMinimized = frame is 1 or 2);

        Assert.AreEqual(2, harness.Game.Updates.Count);
        Assert.AreEqual(2, harness.Game.Renders.Count);
        Assert.AreEqual(2, harness.Graphics.Presents.Count);
    }

    [TestMethod]
    public void Run_PausesWhenUnfocusedAndConfiguredToPauseLoop()
    {
        HostHarness harness = new() { UnfocusedMode = UnfocusedThrottleMode.PauseLoop };
        harness.Platform.Window.IsFocused = false;

        harness.Run(4, (_, frame) => harness.Platform.Window.IsFocused = frame >= 2);

        Assert.AreEqual(2, harness.Game.Updates.Count);
        Assert.AreEqual(2, harness.Game.Renders.Count);
    }

    [TestMethod]
    public void Run_KeepsUpdatingWhenUnfocusedAndOnlyFrameRateIsCapped()
    {
        HostHarness harness = new() { UnfocusedMode = UnfocusedThrottleMode.CapFrameRate };
        harness.Platform.Window.IsFocused = false;

        harness.Run(3);

        Assert.AreEqual(3, harness.Game.Updates.Count);
        Assert.AreEqual(3, harness.Game.Renders.Count);
    }

    [TestMethod]
    public void Run_AppliesUnfocusedFrameRateLimitWhenUnfocused()
    {
        HostHarness harness = new()
        {
            UnfocusedMode = UnfocusedThrottleMode.CapFrameRate,
            UnfocusedFrameRate = 50.0,
            TargetFrameRate = 0.0,
            VerticalSync = VerticalSyncMode.Off
        };

        harness.Platform.Window.IsFocused = false;

        Stopwatch watch = Stopwatch.StartNew();
        harness.Run(3);
        watch.Stop();

        Assert.IsGreaterThan(25.0, watch.Elapsed.TotalMilliseconds, "Three frames limited to the unfocused frame rate must take at least two 20 ms intervals.");
    }

    [TestMethod]
    public void Run_StopsAfterContextRequestsExit()
    {
        HostHarness harness = new();
        harness.Game.UpdateAction = (context, _) => context.Exit();

        harness.Run(3);

        Assert.AreEqual(1, harness.Game.Updates.Count);
        Assert.AreEqual(1, harness.Game.Renders.Count);
        Assert.AreEqual(1, harness.Game.UnloadCount);
    }

    [TestMethod]
    public void Run_StopsWhenWindowStartsClosing()
    {
        HostHarness harness = new();

        harness.Run(3, (_, frame) =>
        {
            if (frame == 1)
            {
                harness.Platform.Window.IsClosing = true;
            }
        });

        Assert.AreEqual(1, harness.Game.Updates.Count);
        Assert.AreEqual(1, harness.Game.Renders.Count);
        Assert.AreEqual(1, harness.Game.UnloadCount);
    }
}
