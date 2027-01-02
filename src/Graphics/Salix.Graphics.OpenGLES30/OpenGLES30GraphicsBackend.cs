using Salix.Graphics.OpenGL;

namespace Salix.Graphics.OpenGLES30;

/// <summary>OpenGL ES 3.0 graphics backend for windows providing <see cref="IOpenGLESPlatformContext"/>.</summary>
public sealed class OpenGLES30GraphicsBackend : IGraphicsBackend
{
    private IOpenGLESPlatformContext? _context;
    private OpenGLRenderingDeviceBackend? _device;
    private int _swapInterval = int.MinValue;

    public string Name => "OpenGLES30";

    public RenderingDevice Initialize(IPlatformWindow window, in GraphicsOptions options)
    {
        IOpenGLESPlatformContext context = window.GetFeature<IOpenGLESPlatformContext>()
            ?? throw new SalixBackendException(SR.ContextFeatureMissing);
        _context = context;
        try
        {
            context.Initialize(options.EnableDebugLayer, options.DepthBits, options.StencilBits, options.UseSrgbBackbuffer);
            GL gl = new(context.GetProcedureAddress);
            _device = new OpenGLRenderingDeviceBackend(gl, options, window.ClientWidth, window.ClientHeight);
            ApplySwapInterval(options.VerticalSync);
            return new RenderingDevice(_device);
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public void ResizeBackbuffer(int width, int height)
    {
        _device!.ValidateSurface();
        _device.SetScreenSize(width, height);
        // The swap interval belongs to the surface, not the context.
        _swapInterval = int.MinValue;
    }

    public void Present(VerticalSyncMode verticalSync)
    {
        ApplySwapInterval(verticalSync);
        _context!.SwapBuffers();
    }

    public void Dispose()
    {
        try
        {
            _device?.Dispose();
        }
        finally
        {
            _device = null;
            IOpenGLESPlatformContext? context = _context;
            _context = null;
            _swapInterval = int.MinValue;
            context?.Dispose();
        }
    }

    private void ApplySwapInterval(VerticalSyncMode verticalSync)
    {
        int interval = verticalSync switch
        {
            VerticalSyncMode.Off => 0,
            VerticalSyncMode.Adaptive => -1,
            _ => 1
        };
        if (interval == _swapInterval) return;
        _context!.SetSwapInterval(interval);
        _swapInterval = interval;
    }
}
