namespace Salix;

/// <summary>
/// Window feature for OpenGL ES 3.0 or later. The graphics backend owns the feature and disposes it
/// on the graphics thread, including after partial initialization. Disposal unbinds and releases the context.
/// </summary>
public interface IOpenGLESPlatformContext : IDisposable
{
    /// <summary>
    /// Creates a context and a single-sample RGBA8 window surface with the requested color encoding,
    /// makes them current on this thread, or throws <see cref="SalixBackendException"/> with the native diagnostic.
    /// When replacing a surface, keep the context current and report <see cref="IPlatformEventSink.OnWindowResized"/>
    /// before drawing again, even if the dimensions did not change.
    /// </summary>
    void Initialize(bool debugContext, int depthBits, int stencilBits, bool srgbBackbuffer);

    /// <summary>Resolves a core or extension entry point, returning zero when unavailable.</summary>
    nint GetProcedureAddress(string procedureName);

    /// <summary>Requests interval 0 (off), 1 (on) or -1 (adaptive, falling back to 1 when unavailable).</summary>
    void SetSwapInterval(int interval);

    /// <summary>Presents the current window surface.</summary>
    void SwapBuffers();
}
