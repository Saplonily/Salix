namespace Salix.Graphics.Dummy;

/// <summary>
/// Dummy graphics backend entry point. It ignores the platform window entirely and creates a virtual rendering
/// device, so headless runs and tests need no GPU, window, or native graphics context.
/// </summary>
public sealed class DummyGraphicsBackend : IGraphicsBackend
{
    private DummyRenderingDeviceBackend? _device;

    public string Name => "Dummy";

    public RenderingDevice Initialize(IPlatformWindow window, in GraphicsOptions options)
    {
        ArgumentNullException.ThrowIfNull(window);

        _device = new DummyRenderingDeviceBackend(window.ClientWidth, window.ClientHeight, options.UseSrgbBackbuffer);
        return new RenderingDevice(_device);
    }

    public void ResizeBackbuffer(int width, int height) => _device?.SetScreenSize(width, height);

    public void Present(VerticalSyncMode verticalSync)
    {
    }

    public void Dispose()
    {
        _device?.Dispose();
        _device = null;
    }
}
