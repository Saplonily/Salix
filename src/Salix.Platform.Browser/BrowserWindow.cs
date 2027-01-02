using System.Runtime.InteropServices.JavaScript;

namespace Salix.Platform.Browser;

internal sealed class BrowserWindow : IPlatformWindow, IBrowserCanvas
{
    internal BrowserWindow(string canvasId) => CanvasId = canvasId;

    public string CanvasId { get; }
    public NativeWindowHandle NativeHandle => default;
    public int ClientWidth { get; internal set; }
    public int ClientHeight { get; internal set; }
    public float DpiScale { get; internal set; }
    public bool IsFocused { get; internal set; }
    public bool IsMinimized => ClientWidth == 0 || ClientHeight == 0;
    public bool IsClosing { get; internal set; }
    public bool IsCursorCaptured => false;
    public WindowMode Mode => WindowMode.Windowed;
    public bool CanChangeMode => false;

    public string Title
    {
        get
        {
            using JSObject document = JSHost.GlobalThis.GetPropertyAsJSObject("document")!;
            return document.GetPropertyAsString("title")!;
        }
        set
        {
            using JSObject document = JSHost.GlobalThis.GetPropertyAsJSObject("document")!;
            document.SetProperty("title", value);
        }
    }

    public bool TrySetMode(WindowMode mode) => false;
    public void SetCursorCaptured(bool captured) { }
    public void Resize(int width, int height) { }
    public void Show() { }
    public TFeature? GetFeature<TFeature>() where TFeature : class
        => typeof(TFeature) == typeof(IBrowserCanvas) ? this as TFeature : null;
    public void Dispose() => IsClosing = true;
}
