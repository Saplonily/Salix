using Android.Views;

namespace Salix.Platform.Android;

internal sealed class AndroidWindow : IPlatformWindow
{
    internal AndroidWindow(Surface surface, int width, int height, float dpiScale, bool focused)
    {
        Context = new AndroidOpenGLESContext(surface);
        ClientWidth = width;
        ClientHeight = height;
        SafeArea = new(0, 0, width, height);
        DpiScale = dpiScale;
        IsFocused = focused;
    }

    internal AndroidOpenGLESContext Context { get; }
    internal IBackNavigation? BackNavigation { get; init; }
    public System.Drawing.Rectangle SafeArea { get; internal set; }
    public NativeWindowHandle NativeHandle => default;
    public int ClientWidth { get; internal set; }
    public int ClientHeight { get; internal set; }
    public float DpiScale { get; internal set; }
    public bool IsFocused { get; internal set; }
    public bool IsMinimized => ClientWidth == 0 || ClientHeight == 0;
    public bool IsClosing { get; private set; }
    public string Title { get; set; } = string.Empty;
    public bool IsCursorCaptured => false;
    public WindowMode Mode => WindowMode.Windowed;
    public bool CanChangeMode => false;
    public bool TrySetMode(WindowMode mode) => false;
    public void SetCursorCaptured(bool captured) { }
    public void Resize(int width, int height) { }
    public void Show() { }

    public TFeature? GetFeature<TFeature>() where TFeature : class
        => typeof(TFeature) == typeof(IOpenGLESPlatformContext) ? Context as TFeature
            : typeof(TFeature) == typeof(IBackNavigation) ? BackNavigation as TFeature : null;

    public void Dispose() => IsClosing = true;
}
