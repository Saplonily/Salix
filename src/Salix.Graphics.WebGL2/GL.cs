using System.Runtime.InteropServices.JavaScript;
using System.Text;

namespace Salix.Graphics.OpenGL;

internal sealed partial class GL : IDisposable
{
    internal const string Module = "Salix.Graphics.WebGL2";
    private readonly JSObject _context;

    internal GL(string canvasId)
    {
        _context = CreateContext(canvasId, JSHost.DotnetInstance) ?? throw new SalixBackendException(SR.ContextCreationFailed);
        MaximumAnisotropy = (float)_context.GetPropertyAsDouble("anisotropy");
        SupportsFloatLinear = _context.GetPropertyAsBoolean("floatLinear");
        SupportsFloatColor = _context.GetPropertyAsBoolean("floatColor");
        SupportsFloatBlend = _context.GetPropertyAsBoolean("floatBlend");
        SupportsDepthClamp = _context.GetPropertyAsBoolean("depthClamp");
        SupportsIndependentBlend = _context.GetPropertyAsBoolean("independentBlend");
    }

    internal float MaximumAnisotropy { get; }
    internal bool SupportsFloatLinear { get; }
    internal bool SupportsFloatColor { get; }
    internal bool SupportsFloatBlend { get; }
    internal bool SupportsDepthClamp { get; }
    internal bool SupportsIndependentBlend { get; }
    internal bool SupportsClampToBorder => false;

    public void Dispose()
    {
        using (_context) UseProgram(0);
    }

    internal bool MatchesSurface(int width, int height) => MatchesSurface(_context, width, height);

    internal void ShaderSource(uint shader, ReadOnlySpan<byte> source)
        => ShaderSource(_context, (int)shader, Encoding.UTF8.GetString(source));

    internal unsafe void DrawBuffers(ReadOnlySpan<DrawBufferMode> buffers)
    {
        fixed (DrawBufferMode* pointer = buffers) DrawBuffers(_context, (int)pointer, buffers.Length);
    }

    private uint CheckHandle(int handle, string operation)
    {
        if (handle == 0) throw new SalixBackendException(IsContextLost() ? SR.WebGLContextLost : SR.NativeOperationFailed(operation, GetError()));
        return (uint)handle;
    }

    [JSImport("createContext", Module)]
    private static partial JSObject? CreateContext(string canvasId, JSObject runtime);

    [JSImport("matchesSurface", Module)]
    private static partial bool MatchesSurface(JSObject context, int width, int height);

    [JSImport("shaderSource", Module)]
    private static partial void ShaderSource(JSObject context, int shader, string source);

    [JSImport("drawBuffers", Module)]
    private static partial void DrawBuffers(JSObject context, int pointer, int length);
}
