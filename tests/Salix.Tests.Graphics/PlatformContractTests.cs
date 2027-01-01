using Salix.Graphics.OpenGLES30;

namespace Salix.Tests.Graphics;

[TestClass]
[GraphicsEnvironment]
public sealed class PlatformContractTests
{
    [TestMethod]
    public void DesktopOpenGLContextCannotSubstituteForOpenGLES()
    {
        using IPlatformBackend platform = BackendSession.CreatePlatform();
        platform.Initialize();
        using IPlatformWindow window = platform.CreateWindow(new WindowOptions { StartVisible = false });
        using OpenGLES30GraphicsBackend graphics = new();
        SalixBackendException error = Assert.ThrowsExactly<SalixBackendException>(() => graphics.Initialize(window, new GraphicsOptions()));
        StringAssert.Contains(error.Message, nameof(IOpenGLESPlatformContext));
    }

    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    public unsafe void Wgl_AdaptiveAfterOffUsesAdaptiveOrNormalSwapInterval()
    {
        using BackendSession session = BackendSession.Start("OpenGL33", 64, 64);
        IOpenGLPlatformContext context = session.Window.GetFeature<IOpenGLPlatformContext>()!;
        var getInterval = (delegate* unmanaged<int>)context.GetProcedureAddress("wglGetSwapIntervalEXT");
        if (getInterval == null)
        {
            Assert.Inconclusive("The driver does not expose WGL swap control.");
        }

        context.SetSwapInterval(1);
        context.SwapBuffers();
        int on = getInterval();
        context.SetSwapInterval(0);
        context.SwapBuffers();
        context.SetSwapInterval(-1);
        context.SwapBuffers();
        int adaptive = getInterval();

        Assert.IsTrue(adaptive == -1 || adaptive == on, $"Adaptive interval was {adaptive}, normal interval was {on}.");
    }

    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    public void Win32_BorderlessStartupRestoresWindowedSizeBeforeFirstRender()
    {
        using SalixApplication app = SalixApplicationBuilder.Create()
            .UsePlatform(BackendSession.CreatePlatform())
            .UseGraphics(BackendSession.CreateGraphics("DirectX11"))
            .ConfigureWindow(options =>
            {
                options.Width = 480;
                options.Height = 320;
                options.StartVisible = false;
                options.Resizable = false;
                options.Mode = WindowMode.BorderlessFullscreen;
            })
            .Build();
        WindowGame game = new();
        app.Start(game);
        IPlatformWindow window = game.Window;
        Assert.IsTrue(window.CanChangeMode);
        Assert.AreEqual(WindowMode.BorderlessFullscreen, window.Mode);
        window.Title = "Salix · window modes";
        Assert.AreEqual("Salix · window modes", window.Title);
        Assert.IsTrue(window.TrySetMode(WindowMode.BorderlessFullscreen));
        Assert.IsTrue(window.TrySetMode(WindowMode.Windowed));
        app.Tick(0);
        Assert.AreEqual(WindowMode.Windowed, window.Mode);
        Assert.AreEqual((480, 320), (window.ClientWidth, window.ClientHeight));
        Assert.AreEqual((480, 320), game.LastResize);

        window.Resize(520, 360);
        app.Tick(0);
        Assert.AreEqual((520, 360), game.LastResize);
        Assert.IsTrue(window.TrySetMode(WindowMode.BorderlessFullscreen));
        app.Tick(0);
        Assert.AreEqual(WindowMode.BorderlessFullscreen, window.Mode);
        Assert.AreEqual((window.ClientWidth, window.ClientHeight), game.LastResize);
        Assert.IsTrue(window.TrySetMode(WindowMode.Windowed));
        app.Tick(0);
        Assert.AreEqual(WindowMode.Windowed, window.Mode);
        Assert.AreEqual((520, 360), game.LastResize);
    }

    [TestMethod]
    [OSCondition(OperatingSystems.Linux)]
    public void X11_HiddenWindowKeepsRequestedModeSeparateFromReportedMode()
    {
        using BackendSession session = BackendSession.Start("OpenGL33", 320, 240);
        IPlatformWindow window = session.Window;
        window.Title = "Salix · 窗口";
        Assert.AreEqual("Salix · 窗口", window.Title);
        Assert.AreEqual(window.CanChangeMode, window.TrySetMode(WindowMode.BorderlessFullscreen));
        Assert.AreEqual(WindowMode.Windowed, window.Mode);
        Assert.IsTrue(window.TrySetMode(WindowMode.Windowed));
        session.Resize(400, 300);
        Assert.AreEqual((400, 300), (window.ClientWidth, window.ClientHeight));
    }

    private sealed class WindowGame : Game
    {
        public (int, int) LastResize { get; private set; }
        protected override void OnResize(int width, int height) => LastResize = (width, height);
    }

    [TestMethod]
    [DynamicData(nameof(BackendCases.All), typeof(BackendCases))]
    public void NativeWindow_ProvidesExpectedHandleDpiAndOpenGlBridge(string backend)
    {
        using BackendSession session = BackendSession.Start(backend, 64, 64);
        IPlatformWindow window = session.Window;

        NativePlatformKind expectedKind = OperatingSystem.IsWindows() ? NativePlatformKind.Win32 : NativePlatformKind.X11;
        Assert.AreEqual(expectedKind, window.NativeHandle.Kind);
        Assert.AreNotEqual(0, window.NativeHandle.WindowHandle);
        Assert.AreNotEqual(0, window.NativeHandle.DisplayHandle);
        Assert.IsNotNull(window.GetFeature<IOpenGLPlatformContext>());
        Assert.IsTrue(float.IsFinite(window.DpiScale) && window.DpiScale > 0);
    }
}
