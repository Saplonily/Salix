using Salix.Graphics.DirectX11;
using Salix.Graphics.OpenGL33;
using Salix.Platform.Linux;
using Salix.Platform.Win32;

namespace Salix.Tests.Graphics;

/// <summary>Renders to a hidden native window and captures its back buffer before presentation.</summary>
internal sealed class BackendSession : IDisposable
{
    private readonly IPlatformBackend _platform;
    private readonly IGraphicsBackend _graphics;

    private BackendSession(IPlatformBackend platform, IPlatformWindow window, IGraphicsBackend graphics, RenderingDevice device)
    {
        _platform = platform;
        _graphics = graphics;
        Window = window;
        Device = device;
    }

    public IPlatformWindow Window { get; }

    public RenderingDevice Device { get; }

    public static BackendSession Start(string backendName, int width, int height)
    {
        IPlatformBackend platform = CreatePlatform();
        IPlatformWindow? window = null;
        IGraphicsBackend? graphics = null;

        try
        {
            platform.Initialize();
            window = platform.CreateWindow(new WindowOptions
            {
                Title = $"Salix {backendName} visual test",
                Width = width,
                Height = height,
                Resizable = false,
                StartVisible = false,
                HighDpi = true
            });

            graphics = CreateGraphics(backendName);
            RenderingDevice device = graphics.Initialize(window, new GraphicsOptions
            {
                VerticalSync = VerticalSyncMode.Off,
                UseSrgbBackbuffer = true
            });

            return new BackendSession(platform, window, graphics, device);
        }
        catch
        {
            graphics?.Dispose();
            window?.Dispose();
            platform.Dispose();
            throw;
        }
    }

    /// <summary>Draws the scene once and returns the back buffer as an image.</summary>
    public RenderedImage RenderAndCapture(VisualScene scene) => RenderAndCapture(scene.Draw);

    public RenderedImage RenderAndCapture(Action<RenderingDevice, int, int> draw)
    {
        draw(Device, Window.ClientWidth, Window.ClientHeight);
        return Capture();
    }

    public RenderedImage Capture() => Capture(Device, Window);

    public static RenderedImage Capture(RenderingDevice device, IPlatformWindow window)
    {
        int width = window.ClientWidth;
        int height = window.ClientHeight;
        byte[] pixels = device.CaptureBackbuffer(width, height);

        // The back buffer alpha is not part of the visible frame, and blend states that write alpha would otherwise make
        // the reference images translucent, so the captured frame is stored as opaque.
        for (int index = 3; index < pixels.Length; index += 4)
        {
            pixels[index] = 255;
        }

        return new RenderedImage(width, height, pixels);
    }

    public void RenderAndPresent(VisualScene scene, VerticalSyncMode verticalSync = VerticalSyncMode.Off)
    {
        scene.Draw(Device, Window.ClientWidth, Window.ClientHeight);
        _graphics.Present(verticalSync);
    }

    public void Resize(int width, int height)
    {
        Window.Resize(width, height);

        // X11 delivers the actual framebuffer size on a later event pump.
        var sink = new ResizeEventSink();
        bool resized = SpinWait.SpinUntil(() =>
        {
            _platform.PumpEvents(sink);
            return Window.ClientWidth == width && Window.ClientHeight == height;
        }, TimeSpan.FromSeconds(5));
        Assert.IsTrue(resized, $"Expected {width}x{height}, got {Window.ClientWidth}x{Window.ClientHeight}.");
        _graphics.ResizeBackbuffer(width, height);
    }

    public void Dispose()
    {
        _graphics.Dispose();
        Window.Dispose();
        _platform.Dispose();
    }

    public static IPlatformBackend CreatePlatform()
    {
        if (OperatingSystem.IsWindows())
        {
            return new Win32PlatformBackend();
        }

        if (OperatingSystem.IsLinux())
        {
            return new LinuxPlatformBackend();
        }

        throw new PlatformNotSupportedException();
    }

    public static IGraphicsBackend CreateGraphics(string backendName) => backendName switch
    {
        "OpenGL33" => new OpenGL33GraphicsBackend(),
        "DirectX11" when OperatingSystem.IsWindows() => new DirectX11GraphicsBackend(),
        _ => throw new ArgumentOutOfRangeException(nameof(backendName), backendName, "Unknown graphics backend.")
    };

    private sealed class ResizeEventSink : IPlatformEventSink
    {
        public void OnWindowResized(int width, int height) { }
        public void OnWindowFocusChanged(bool focused) { }
        public void OnWindowMinimized(bool minimized) { }
        public void OnWindowClosing() { }
        public void OnKeyEvent(KeyCode key, bool isDown, bool isRepeat, double? timestampSeconds) { }
        public void OnTextInput(uint utf32CodePoint, double? timestampSeconds) { }
        public void OnMouseMove(float x, float y, double? timestampSeconds) { }
        public void OnMouseMoveRelative(float deltaX, float deltaY, double? timestampSeconds) { }
        public void OnMouseButton(MouseButton button, bool isDown, double? timestampSeconds) { }
        public void OnMouseButtonCancel(MouseButton button, double? timestampSeconds) { }
        public void OnMouseWheel(float deltaX, float deltaY, double? timestampSeconds) { }
        public void OnTouchDown(int id, float x, float y, TouchTool tool, float? pressure, double? timestampSeconds) { }
        public void OnTouchMove(int id, float x, float y, float? pressure, double? timestampSeconds) { }
        public void OnTouchUp(int id, float x, float y, float? pressure, double? timestampSeconds) { }
        public void OnTouchCancel(int id, double? timestampSeconds) { }
    }
}
