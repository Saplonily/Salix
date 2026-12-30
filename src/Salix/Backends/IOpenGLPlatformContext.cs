namespace Salix;

/// <summary>
/// OpenGL context capability provided by the platform backend. Graphics backends request it through <see cref="IPlatformWindow.GetFeature{TFeature}"/>,
/// so they can create and switch OpenGL contexts without knowing the concrete platform implementation.
/// </summary>
public interface IOpenGLPlatformContext : IDisposable
{
    /// <summary>Creates and activates an OpenGL context with the requested version and default framebuffer format on the current window.</summary>
    bool Initialize(int majorVersion, int minorVersion, bool coreProfile, bool debugContext, int depthBits, int stencilBits, bool srgbBackbuffer);

    /// <summary>Binds the context to the calling thread.</summary>
    void MakeCurrent();

    /// <summary>Unbinds the context from the calling thread.</summary>
    void ClearCurrent();

    /// <summary>Swaps the front and back buffers, leaving presentation to the platform.</summary>
    void SwapBuffers();

    /// <summary>
    /// Requests a swap interval: 0 disables vertical sync, 1 enables it, and -1 requests adaptive sync with a fallback to 1.
    /// Platforms without swap control retain the driver default.
    /// </summary>
    void SetSwapInterval(int interval);

    /// <summary>Resolves an OpenGL entry point address, returning 0 when not found.</summary>
    nint GetProcedureAddress(string procedureName);
}
