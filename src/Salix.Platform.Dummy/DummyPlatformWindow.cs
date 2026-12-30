namespace Salix.Platform.Dummy;

/// <summary>
/// Virtual window for headless runs. It records title, size, and visibility requests without creating a native
/// window, reports a fixed 1.0 DPI scale, and never provides platform features such as an OpenGL context.
/// Closing is controlled externally through <see cref="RequestClose"/>.
/// </summary>
internal sealed class DummyPlatformWindow : IPlatformWindow
{
    private bool _disposed;

    public DummyPlatformWindow(in WindowOptions options)
    {
        Title = options.Title;
        ClientWidth = options.Width;
        ClientHeight = options.Height;
    }

    public NativeWindowHandle NativeHandle => new(NativePlatformKind.Unknown, 0, 0);

    public int ClientWidth { get; private set; }

    public int ClientHeight { get; private set; }

    public float DpiScale => 1.0f;

    public bool IsFocused => true;

    public bool IsCursorCaptured { get; private set; }

    public bool IsMinimized => false;

    public bool IsClosing { get; private set; }

    public string Title { get; private set; }

    public bool IsShown { get; private set; }

    public bool IsDisposed => _disposed;

    /// <summary>Marks the window as closing, as if the user had asked to close it.</summary>
    public void RequestClose() => IsClosing = true;

    public void SetTitle(string title)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        Title = title;
    }

    public void SetCursorCaptured(bool captured)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        IsCursorCaptured = captured;
    }

    public void Resize(int width, int height)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ClientWidth = width;
        ClientHeight = height;
    }

    public void Show()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        IsShown = true;
    }

    public TFeature? GetFeature<TFeature>()
        where TFeature : class
        => null;

    public void Dispose() => _disposed = true;
}
