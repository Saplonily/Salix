namespace Salix.Tests;

[TestClass]
public sealed class WindowResizeTests
{
    [TestMethod]
    public void Resize_RebuildsBackbufferBeforeResizeCallbackAndRender()
    {
        HostHarness harness = new();

        harness.Run(1, (sink, frame) =>
        {
            if (frame == 0)
            {
                sink.OnWindowResized(800, 600);
            }
        });

        Assert.AreEqual(1, harness.Graphics.Resizes.Count);
        Assert.AreEqual((800, 600), harness.Graphics.Resizes[0]);
        Assert.AreEqual(1, harness.Game.Resizes.Count);
        Assert.AreEqual((800, 600), harness.Game.Resizes[0]);
        harness.Journal.AssertOrder("graphics.ResizeBackbuffer(800x600)", "game.OnResize(800x600)", "game.OnUpdate", "game.OnRender");
    }

    [TestMethod]
    public void Resize_CoalescesSeveralEventsIntoOneBackbufferResize()
    {
        HostHarness harness = new();

        harness.Run(1, (sink, frame) =>
        {
            if (frame == 0)
            {
                sink.OnWindowResized(800, 600);
                sink.OnWindowResized(1024, 768);
            }
        });

        Assert.AreEqual(1, harness.Graphics.Resizes.Count);
        Assert.AreEqual((1024, 768), harness.Graphics.Resizes[0]);
        Assert.AreEqual(1, harness.Game.Resizes.Count);
        Assert.AreEqual((1024, 768), harness.Game.Resizes[0]);
    }

    [TestMethod]
    public void Resize_IgnoresNonPositiveSizes()
    {
        HostHarness harness = new();

        harness.Run(1, (sink, frame) =>
        {
            if (frame == 0)
            {
                sink.OnWindowResized(0, 600);
                sink.OnWindowResized(800, 0);
                sink.OnWindowResized(-10, -10);
            }
        });

        Assert.IsEmpty(harness.Graphics.Resizes);
        Assert.IsEmpty(harness.Game.Resizes);
    }

    [TestMethod]
    public void Resize_IsDispatchedWhileGameplayIsPaused()
    {
        HostHarness harness = new() { UnfocusedMode = UnfocusedThrottleMode.PauseLoop };
        harness.Game.ResizeAction = (context, _, _) => Assert.IsFalse(context.Window.IsFocused);

        harness.Run(2, (sink, frame) =>
        {
            harness.Platform.Window.IsFocused = frame == 1;
            if (frame == 0)
            {
                sink.OnWindowResized(800, 600);
            }
        });

        CollectionAssert.AreEqual(new[] { (800, 600) }, harness.Graphics.Resizes);
        CollectionAssert.AreEqual(new[] { (800, 600) }, harness.Game.Resizes);
        Assert.HasCount(1, harness.Game.Updates);
        harness.Journal.AssertOrder("graphics.ResizeBackbuffer(800x600)", "game.OnResize(800x600)", "game.OnUpdate", "game.OnRender");
    }

    [TestMethod]
    public void Resize_IsNotDispatchedWithoutAPlatformEvent()
    {
        HostHarness harness = new();

        harness.Run(2);

        Assert.IsEmpty(harness.Graphics.Resizes);
        Assert.IsEmpty(harness.Game.Resizes);
    }

    [TestMethod]
    public void Resize_IsDispatchedOncePerRequestedSize()
    {
        HostHarness harness = new();

        harness.Run(4, (sink, frame) =>
        {
            if (frame is 0 or 2)
            {
                sink.OnWindowResized(640 + frame, 480 + frame);
            }
        });

        Assert.AreEqual(2, harness.Graphics.Resizes.Count);
        Assert.AreEqual((640, 480), harness.Graphics.Resizes[0]);
        Assert.AreEqual((642, 482), harness.Graphics.Resizes[1]);
    }
}
