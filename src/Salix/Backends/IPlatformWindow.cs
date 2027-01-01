namespace Salix;

/// <summary>Operating-system window created and maintained by the platform backend.</summary>
public interface IPlatformWindow : IDisposable
{
    NativeWindowHandle NativeHandle { get; }

    /// <summary>Client area width in physical pixels.</summary>
    int ClientWidth { get; }

    /// <summary>Client area height in physical pixels.</summary>
    int ClientHeight { get; }

    /// <summary>Unobscured UI bounds in client pixels. May change independently of the client size or be empty.</summary>
    System.Drawing.Rectangle SafeArea => new(0, 0, ClientWidth, ClientHeight);

    /// <summary>DPI scale of the monitor that hosts the window; 1.0 at 96 DPI.</summary>
    float DpiScale { get; }

    bool IsFocused { get; }

    /// <summary>Whether the cursor is currently captured for relative mouse input. Capture ends when the window loses focus.</summary>
    bool IsCursorCaptured { get; }

    bool IsMinimized { get; }

    /// <summary>The user asked to close the window, for example by clicking the close button; the main loop exits in order based on this.</summary>
    bool IsClosing { get; }

    string Title { get; set; }

    /// <summary>Current mode, which can differ from a pending request.</summary>
    WindowMode Mode { get; }

    /// <summary>Whether this window supports requesting a mode change.</summary>
    bool CanChangeMode { get; }

    /// <summary>Returns true if the request was accepted, not necessarily applied. Read <see cref="Mode"/> for the result.</summary>
    bool TrySetMode(WindowMode mode);

    /// <summary>
    /// Captures or releases the cursor. While captured, the cursor is hidden and confined to the window and motion is
    /// reported through <see cref="Input.RelativeMouseDelta"/>. Explicitly releasing capture returns the cursor to the
    /// client-area center; focus loss releases capture without repositioning the cursor. A capture request is ignored
    /// while the window is unfocused.
    /// </summary>
    void SetCursorCaptured(bool captured);

    /// <summary>Requests a windowed client size in physical pixels. Actual dimensions may change asynchronously.</summary>
    void Resize(int width, int height);

    void Show();

    /// <summary>Queries a platform extension such as <see cref="IOpenGLPlatformContext"/> or <see cref="IOpenGLESPlatformContext"/>; returns null when unsupported.</summary>
    TFeature? GetFeature<TFeature>() where TFeature : class;
}
