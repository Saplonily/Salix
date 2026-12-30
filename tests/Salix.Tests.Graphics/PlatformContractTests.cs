namespace Salix.Tests.Graphics;

[TestClass]
[GraphicsEnvironment]
public sealed class PlatformContractTests
{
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
