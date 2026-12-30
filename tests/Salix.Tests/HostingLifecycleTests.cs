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
        List<SalixContext> seen = [];
        harness.Game.UpdateAction = (context, _) => seen.Add(context);

        harness.Run(3);

        SalixContext context = harness.Game.Context ?? throw new AssertFailedException("OnLoad did not receive a context.");
        Assert.AreSame(harness.Platform.Window, context.Window);
        Assert.AreSame(harness.Graphics.Device, context.RenderingDevice);
        Assert.AreEqual("FakeRenderingDevice", context.RenderingDevice.BackendName);
        Assert.IsNotNull(context.Input);
        Assert.AreEqual(3, seen.Count);

        foreach (SalixContext updateContext in seen)
        {
            Assert.AreSame(context, updateContext);
        }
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

        InvalidOperationException propagated = Assert.ThrowsExactly<InvalidOperationException>(() => harness.Run(2));

        Assert.AreSame(renderFailure, propagated);
        Assert.IsEmpty(harness.Graphics.Presents, "A frame that failed to render must not be presented.");
        Assert.AreEqual(1, harness.Game.UnloadCount);
        harness.Journal.AssertOrder("game.OnRender", "game.OnUnload", "graphics.Dispose", "window.Dispose", "platform.Dispose");
    }

    [TestMethod]
    public void Run_RejectsNullApplication()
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
