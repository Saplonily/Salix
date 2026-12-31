namespace Salix.Tests;

[TestClass]
public sealed class HostingLifecycleTests
{
    [TestMethod]
    public void Run_InvokesCallbacksInDocumentedOrder()
    {
        HostHarness harness = new() { StartVisible = true };

        harness.Run(1);

        harness.Journal.AssertOrder(
            "platform.Initialize",
            "platform.CreateWindow",
            "graphics.Initialize",
            "game.OnLoad",
            "window.Show",
            "game.OnUpdate",
            "game.OnRender",
            "graphics.Present",
            "game.OnUnload",
            "graphics.Dispose",
            "window.Dispose",
            "platform.Dispose");
    }

    [TestMethod]
    public void Run_SkipsShowWhenWindowStartsHidden()
    {
        HostHarness harness = new() { StartVisible = false };

        harness.Run(1);

        Assert.IsFalse(harness.Platform.Window.IsShown);
        Assert.AreEqual(0, harness.Journal.Count("window.Show"));
    }

    [TestMethod]
    public void Run_ExposesOneContextWithWindowDeviceAndInput()
    {
        HostHarness harness = new();
        RecordingGame game = harness.Game;
        Assert.ThrowsExactly<InvalidOperationException>(() => _ = game.Context);
        List<SalixContext> seen = [];
        game.LoadAction = context =>
        {
            Assert.AreSame(harness.Platform.Window, game.Window);
            Assert.AreSame(harness.Graphics.Device, game.RenderingDevice);
            Assert.AreSame(context.Input, game.Input);
            seen.Add(context);
        };
        game.UpdateAction = (context, _) => seen.Add(context);
        game.UnloadAction = seen.Add;

        harness.Run(3);

        Assert.HasCount(5, seen);
        foreach (SalixContext context in seen)
        {
            Assert.AreSame(seen[0], context);
        }
        Assert.ThrowsExactly<InvalidOperationException>(() => _ = game.Context);
    }

    [TestMethod]
    public void Run_CreatesWindowWithConfiguredOptions()
    {
        HostHarness harness = new();
        harness.ConfigureWindow = options =>
        {
            options.Title = "Salix Tests";
            options.Width = 1024;
            options.Height = 768;
            options.Resizable = false;
            options.HighDpi = false;
        };

        harness.Run(1);

        WindowOptions created = harness.Platform.CreatedWith ?? throw new AssertFailedException("CreateWindow was not called.");
        Assert.AreEqual("Salix Tests", created.Title);
        Assert.AreEqual(1024, created.Width);
        Assert.AreEqual(768, created.Height);
        Assert.IsFalse(created.Resizable);
        Assert.IsFalse(created.HighDpi);
    }

    [TestMethod]
    public void Run_InitializesGraphicsWithWindowAndConfiguredOptions()
    {
        HostHarness harness = new() { VerticalSync = VerticalSyncMode.Adaptive };
        harness.ConfigureGraphics = options =>
        {
            options.UseSrgbBackbuffer = false;
            options.DepthBits = 32;
            options.StencilBits = 0;
            options.EnableDebugLayer = true;
        };

        harness.Run(2);

        Assert.AreSame(harness.Platform.Window, harness.Graphics.InitializedWindow);

        GraphicsOptions initialized = harness.Graphics.InitializedWith ?? throw new AssertFailedException("Graphics Initialize was not called.");
        Assert.AreEqual(VerticalSyncMode.Adaptive, initialized.VerticalSync);
        Assert.IsFalse(initialized.UseSrgbBackbuffer);
        Assert.AreEqual(32, initialized.DepthBits);
        Assert.AreEqual(0, initialized.StencilBits);
        Assert.IsTrue(initialized.EnableDebugLayer);

        Assert.AreEqual(2, harness.Graphics.Presents.Count);
        CollectionAssert.AreEqual(new[] { VerticalSyncMode.Adaptive, VerticalSyncMode.Adaptive }, harness.Graphics.Presents);
    }

    [TestMethod]
    public void Run_CallsUnloadOnceBeforeDisposingBackends()
    {
        HostHarness harness = new();

        harness.Run(3);

        Assert.AreEqual(1, harness.Game.UnloadCount);
        harness.Journal.AssertOrder("game.OnUnload", "graphics.Dispose", "window.Dispose", "platform.Dispose");
        Assert.IsTrue(harness.Graphics.IsDisposed);
        Assert.IsTrue(harness.Platform.Window.IsDisposed);
        Assert.IsTrue(harness.Platform.IsDisposed);
    }

    [TestMethod]
    public void Run_PropagatesLoadFailureAfterTeardown()
    {
        HostHarness harness = new();
        harness.Game.LoadAction = _ => throw new InvalidOperationException("load failed");

        Assert.ThrowsExactly<InvalidOperationException>(() => { _ = harness.Run(2); });

        Assert.AreEqual(0, harness.Game.Updates.Count);
        Assert.AreEqual(1, harness.Game.UnloadCount);
        harness.Journal.AssertOrder("game.OnLoad", "game.OnUnload", "graphics.Dispose", "window.Dispose", "platform.Dispose");
        Assert.IsTrue(harness.Graphics.IsDisposed);
        Assert.IsTrue(harness.Platform.IsDisposed);
    }

    [TestMethod]
    public void Run_PropagatesUpdateFailureAfterTeardown()
    {
        HostHarness harness = new();
        int updates = 0;
        harness.Game.UpdateAction = (_, _) =>
        {
            if (++updates == 2)
            {
                throw new InvalidOperationException("update failed");
            }
        };

        Assert.ThrowsExactly<InvalidOperationException>(() => { _ = harness.Run(4); });

        Assert.AreEqual(2, harness.Game.Updates.Count);
        Assert.AreEqual(1, harness.Game.Renders.Count);
        Assert.AreEqual(1, harness.Game.UnloadCount);
        harness.Journal.AssertOrder("game.OnUnload", "graphics.Dispose", "window.Dispose", "platform.Dispose");
    }

    [TestMethod]
    public void Run_PreservesRenderFailureWhenUnloadAlsoFails()
    {
        HostHarness harness = new();
        InvalidOperationException renderFailure = new("render failed");
        harness.Game.RenderAction = (_, _) => throw renderFailure;
        harness.Game.UnloadAction = _ => throw new InvalidOperationException("unload failed");
        harness.Graphics.DisposeFailure = new InvalidOperationException("graphics cleanup failed");

        InvalidOperationException propagated = Assert.ThrowsExactly<InvalidOperationException>(() => harness.Run(2));

        Assert.AreSame(renderFailure, propagated);
        Assert.ThrowsExactly<InvalidOperationException>(() => _ = harness.Game.Context);
        Assert.IsEmpty(harness.Graphics.Presents, "A frame that failed to render must not be presented.");
        Assert.AreEqual(1, harness.Game.UnloadCount);
        harness.Journal.AssertOrder("game.OnRender", "game.OnUnload", "graphics.Dispose", "window.Dispose", "platform.Dispose");
    }

    [TestMethod]
    public void Start_FailedInitializationCleansUpWithoutBindingGame()
    {
        HostHarness host = new();
        using SalixApplication app = host.Build();
        host.Graphics.InitializeFailure = new InvalidOperationException("initialization failed");
        host.Graphics.DisposeFailure = new InvalidOperationException("disposal failed");

        var error = Assert.ThrowsExactly<InvalidOperationException>(() => app.Start(host.Game));

        Assert.AreSame(host.Graphics.InitializeFailure, error);
        Assert.AreEqual(0, host.Game.UnloadCount);
        host.Journal.AssertOrder("graphics.Initialize", "graphics.Dispose", "window.Dispose", "platform.Dispose");
        Assert.ThrowsExactly<ObjectDisposedException>(() => app.Start(host.Game));
    }

    [TestMethod]
    public void Session_RejectsReentryAndDoubleBindingWithoutDisturbingTheActiveGame()
    {
        HostHarness host = new();
        using SalixApplication app = host.Build();
        using SalixApplication other = new HostHarness().Build();
        Assert.ThrowsExactly<InvalidOperationException>(() => app.Tick(0));
        host.Game.UpdateAction = (_, _) =>
        {
            Assert.ThrowsExactly<InvalidOperationException>(() => app.Tick(0));
            Assert.ThrowsExactly<InvalidOperationException>(app.Suspend);
            Assert.ThrowsExactly<InvalidOperationException>(app.Dispose);
        };
        app.Start(host.Game);
        Assert.ThrowsExactly<InvalidOperationException>(() => app.Start(host.Game));
        Assert.ThrowsExactly<InvalidOperationException>(() => other.Start(host.Game));
        Assert.AreSame(host.Platform.Window, host.Game.Window);
        Assert.IsTrue(app.Tick(0));
        Assert.HasCount(1, host.Graphics.Presents);
        Assert.AreEqual(0, host.Game.UnloadCount);
    }

    [TestMethod]
    public void RequestExit_WhileSuspendedSharesGameStateWithoutResumingOrUnloading()
    {
        HostHarness host = new();
        using SalixApplication app = host.Build();
        host.Game.SuspendAction = () => Assert.IsTrue(host.Game.Context.IsSuspended);
        host.Game.ResumeAction = () => Assert.IsFalse(host.Game.Context.IsSuspended);
        app.Start(host.Game);
        app.Suspend();
        app.Resume();
        app.Suspend();
        app.RequestExit();
        app.RequestExit();
        Assert.IsTrue(host.Game.Context.ExitRequested);
        Assert.IsFalse(app.Tick(0));
        Assert.IsEmpty(host.Game.Updates);
        Assert.AreEqual(1, host.Journal.Count("game.OnResume"));
        Assert.AreEqual(0, host.Game.UnloadCount);
    }

    [TestMethod]
    public void Session_RejectsDrivingFromAnotherThread()
    {
        HostHarness host = new();
        using SalixApplication app = host.Build();
        app.Start(host.Game);
        Exception? error = null;
        Thread thread = new(() =>
        {
            try
            {
                app.Tick(0);
            }
            catch (Exception caught)
            {
                error = caught;
            }
        });
        thread.Start();
        thread.Join();

        Assert.IsInstanceOfType<InvalidOperationException>(error);
        Assert.IsEmpty(host.Game.Updates);
        Assert.IsTrue(app.Tick(0));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Session_SuspensionCallbackFailureEndsSession(bool resuming)
    {
        HostHarness host = new();
        using SalixApplication app = host.Build();
        app.Start(host.Game);
        if (resuming) app.Suspend();
        var failure = new InvalidOperationException("lifecycle failed");
        host.Game.SuspendAction = host.Game.ResumeAction = () => throw failure;
        host.Game.UnloadAction = _ => throw new InvalidOperationException("unload failed");

        Action transition = resuming ? app.Resume : app.Suspend;
        Assert.AreSame(failure, Assert.ThrowsExactly<InvalidOperationException>(transition));
        Assert.AreEqual(1, host.Game.UnloadCount);
        Assert.IsTrue(host.Platform.IsDisposed);
        Assert.ThrowsExactly<InvalidOperationException>(() => _ = host.Game.Context);
    }

    [TestMethod]
    public void Dispose_PropagatesFirstTeardownFailureAfterReleasingAllBackends()
    {
        HostHarness host = new();
        using SalixApplication app = host.Build();
        var failure = new InvalidOperationException("unload failed");
        host.Game.UnloadAction = _ => throw failure;
        host.Graphics.DisposeFailure = new InvalidOperationException("disposal failed");
        app.Start(host.Game);
        app.Suspend();

        Assert.AreSame(failure, Assert.ThrowsExactly<InvalidOperationException>(app.Dispose));
        app.Dispose();
        Assert.AreEqual(1, host.Game.UnloadCount);
        host.Journal.AssertOrder("game.OnSuspend", "game.OnUnload", "graphics.Dispose", "window.Dispose", "platform.Dispose");
        Assert.ThrowsExactly<InvalidOperationException>(() => _ = host.Game.Window);
        Assert.ThrowsExactly<ObjectDisposedException>(() => app.Tick(0));
    }

    [TestMethod]
    public void Run_RejectsNullGame()
    {
        HostHarness harness = new();
        using SalixApplication application = harness.Build();

        Assert.ThrowsExactly<ArgumentNullException>(() => application.Run(null!));
    }

    [TestMethod]
    public void Dispose_AfterRunIsIdempotent()
    {
        HostHarness harness = new();
        SalixApplication application = harness.Run(1);

        application.Dispose();
        application.Dispose();

        Assert.AreEqual(1, harness.Journal.Count("graphics.Dispose"));
        Assert.AreEqual(1, harness.Journal.Count("window.Dispose"));
        Assert.AreEqual(1, harness.Journal.Count("platform.Dispose"));
    }

    [TestMethod]
    public void Run_ReportsBackendNames()
    {
        HostHarness harness = new();

        SalixApplication application = harness.Run(1);

        Assert.AreEqual("FakePlatform", application.PlatformName);
        Assert.AreEqual("FakeGraphics", application.GraphicsName);
    }
}
