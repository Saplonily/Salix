using System.Runtime.InteropServices.JavaScript;
using Salix.Graphics.OpenGL;

[assembly: System.Runtime.Versioning.SupportedOSPlatform("browser")]

namespace Salix.Graphics.WebGL2;

/// <summary>WebGL 2 backend for a browser window exposing <see cref="IBrowserCanvas"/>.</summary>
public sealed class WebGL2GraphicsBackend : IGraphicsBackend
{
    private GL? _gl;
    private OpenGLRenderingDeviceBackend? _device;
    private bool _debug;

    private WebGL2GraphicsBackend() { }

    /// <summary>Loads the JavaScript bindings before synchronous device initialization on the browser main thread.</summary>
    public static async Task<WebGL2GraphicsBackend> CreateAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            using JSObject document = JSHost.GlobalThis.GetPropertyAsJSObject("document")!;
            Uri url = new(new Uri(document.GetPropertyAsString("baseURI")!), "_content/Salix.Graphics.WebGL2/salix-webgl.js");
            await JSHost.ImportAsync(GL.Module, url.AbsoluteUri, cancellationToken);
            return new WebGL2GraphicsBackend();
        }
        catch (JSException error)
        {
            throw new SalixBackendException(SR.WebGLInitializationFailed(error.Message), error);
        }
    }

    public string Name => "WebGL2";

    public RenderingDevice Initialize(IPlatformWindow window, in GraphicsOptions options)
    {
        IBrowserCanvas canvas = window.GetFeature<IBrowserCanvas>()
            ?? throw new SalixBackendException(SR.ContextFeatureMissing);
        try
        {
            _debug = options.EnableDebugLayer;
            _gl = new GL(canvas.CanvasId);
            _device = new OpenGLRenderingDeviceBackend(_gl, options, window.ClientWidth, window.ClientHeight);
            _device.CreatePresentationProgram();
            ResizeBackbuffer(window.ClientWidth, window.ClientHeight);
            return new RenderingDevice(_device);
        }
        catch (JSException error)
        {
            Dispose();
            throw new SalixBackendException(SR.WebGLInitializationFailed(error.Message), error);
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public void ResizeBackbuffer(int width, int height) => _device!.ResizeDrawingBuffer(width, height);

    public void Present(VerticalSyncMode verticalSync)
    {
        if (_gl!.IsContextLost()) throw new SalixBackendException(SR.WebGLContextLost);
        _device!.Present(_debug);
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
            _gl?.Dispose();
            _gl = null;
        }
    }
}
