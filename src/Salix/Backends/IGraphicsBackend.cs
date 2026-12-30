namespace Salix;

/// <summary>Graphics backend: binds a platform window, creates a <see cref="RenderingDevice"/>, and presents through its swap chain.</summary>
public interface IGraphicsBackend : IDisposable
{
    string Name { get; }

    /// <summary>Binds an existing window and finishes graphics device initialization.</summary>
    RenderingDevice Initialize(IPlatformWindow window, in GraphicsOptions options);

    /// <summary>Notifies the backend that the backbuffer size changed.</summary>
    void ResizeBackbuffer(int width, int height);

    /// <summary>Presents the current frame.</summary>
    void Present(VerticalSyncMode verticalSync);
}
