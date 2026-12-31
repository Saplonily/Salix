namespace Salix.Tests;

/// <summary>Window double whose focus, minimization, client size, and closing state are driven directly by tests.</summary>
internal sealed class FakePlatformWindow : IPlatformWindow
{
    private readonly HostJournal _journal;

    public FakePlatformWindow(HostJournal journal) => _journal = journal;

    public int ClientWidth { get; set; } = 1280;

    public int ClientHeight { get; set; } = 720;

    public float DpiScale { get; set; } = 1.0f;

    private bool _isFocused = true;

    public bool IsFocused
    {
        get => _isFocused;
        set
        {
            _isFocused = value;
            if (!value)
            {
                IsCursorCaptured = false;
            }
        }
    }

    public bool IsCursorCaptured { get; private set; }

    public void SetCursorCaptured(bool captured) => IsCursorCaptured = captured && IsFocused;

    public bool IsMinimized { get; set; }

    public bool IsClosing { get; set; }

    public bool IsShown { get; private set; }

    public bool IsDisposed { get; private set; }

    public string Title { get; set; } = string.Empty;

    public WindowMode Mode { get; private set; }

    public bool CanChangeMode => true;

    public List<(int Width, int Height)> ResizeRequests { get; } = [];

    public NativeWindowHandle NativeHandle => new(NativePlatformKind.Win32, 0x1234, 0x5678);

    public bool TrySetMode(WindowMode mode)
    {
        Mode = mode;
        return true;
    }

    public void Resize(int width, int height) => ResizeRequests.Add((width, height));

    public void Show()
    {
        IsShown = true;
        _journal.Record("window.Show");
    }

    public TFeature? GetFeature<TFeature>()
        where TFeature : class
        => null;

    public void Dispose()
    {
        IsDisposed = true;
        _journal.Record("window.Dispose");
    }
}
