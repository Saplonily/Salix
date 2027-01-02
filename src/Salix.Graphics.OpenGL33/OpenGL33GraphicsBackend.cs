using Salix.Graphics.OpenGL;

namespace Salix.Graphics.OpenGL33;

/// <summary>
/// OpenGL 3.3 Core Profile graphics backend entry point. It obtains the platform-provided
/// OpenGL context through <see cref="IPlatformWindow.GetFeature{TFeature}"/>, which keeps it decoupled from the concrete platform.
/// </summary>
public sealed class OpenGL33GraphicsBackend : IGraphicsBackend
{
    private IOpenGLPlatformContext? _context;
    private OpenGLRenderingDeviceBackend? _device;
    private int _swapInterval = int.MinValue;

    public string Name => "OpenGL33";

    public RenderingDevice Initialize(IPlatformWindow window, in GraphicsOptions options)
    {
        IOpenGLPlatformContext context = window.GetFeature<IOpenGLPlatformContext>()
            ?? throw new SalixBackendException(SR.ContextFeatureMissing);

        if (!context.Initialize(
                3,
                3,
                coreProfile: true,
                debugContext: options.EnableDebugLayer,
                depthBits: options.DepthBits,
                stencilBits: options.StencilBits,
                srgbBackbuffer: options.UseSrgbBackbuffer))
        {
            throw new SalixBackendException(SR.ContextCreationFailed);
        }

        _context = context;
        try
        {
            context.MakeCurrent();
            GL gl = new(name =>
            {
                nint address = context.GetProcedureAddress(name);
                // A 3.3 driver exposing ARB_draw_buffers_blend may only export the suffixed entry points.
                return address == 0 && name is "glBlendFuncSeparatei" or "glBlendEquationSeparatei"
                    ? context.GetProcedureAddress(name + "ARB") : address;
            });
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
        _device?.SetScreenSize(width, height);
    }

    public void Present(VerticalSyncMode verticalSync)
    {
        if (_context is null)
        {
            return;
        }

        ApplySwapInterval(verticalSync);
        _context.SwapBuffers();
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
            IOpenGLPlatformContext? context = _context;
            _context = null;
            _swapInterval = int.MinValue;
            context?.ClearCurrent();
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

        if (_swapInterval == interval)
        {
            return;
        }

        _context?.SetSwapInterval(interval);
        _swapInterval = interval;
    }
}
