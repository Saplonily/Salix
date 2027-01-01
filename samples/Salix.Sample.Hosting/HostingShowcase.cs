using System.Numerics;
using Salix.Actions;
using Salix.Rendering;
using Salix.Resource;

namespace Salix.Sample.Hosting;

internal sealed class HostingShowcase : Game
{
    internal const int Width = 960;
    internal const int Height = 540;

    private static readonly CanvasMaterial Smooth = CanvasMaterial.Default.WithSampler(SamplerState.LinearClamp);
    private static readonly Vector4 Panel = new(0.035f, 0.055f, 0.10f, 1.0f);
    private static readonly Vector4 Rule = new(0.12f, 0.17f, 0.27f, 1.0f);
    private static readonly Vector4 Muted = new(0.58f, 0.68f, 0.81f, 1.0f);
    private static readonly Vector4 Mint = new(0.22f, 0.90f, 0.72f, 1.0f);
    private static readonly Vector4 Amber = new(1.0f, 0.61f, 0.23f, 1.0f);

    private readonly InputActions _controls = new();
    private readonly ButtonAction _exit;
    private readonly ButtonAction _toggleVSync;
    private readonly ButtonAction _toggleFullscreen;
    private readonly ButtonAction _toggleTargetRate;
    private readonly ButtonAction _toggleUnfocusedMode;
    private readonly ButtonAction _suspend;
    private readonly ButtonAction _resize;

    private ContentManager<string>? _content;
    private Renderer2D _renderer = null!;
    private BitmapFont _font = null!;
    private double _elapsed;
    private int _fixedUpdates;
    private int _frameUpdates;
    private int _resizeIndex;
    private ulong _frameLimit;
    private ulong _renderedFrames;

    internal bool SuspendRequested { get; private set; }

    public HostingShowcase()
    {
        _exit = _controls.Add(new ButtonAction(KeyCode.Escape));
        _toggleVSync = _controls.Add(new ButtonAction(KeyCode.V));
        _toggleFullscreen = _controls.Add(new ButtonAction(KeyCode.F11));
        _toggleTargetRate = _controls.Add(new ButtonAction(KeyCode.T));
        _toggleUnfocusedMode = _controls.Add(new ButtonAction(KeyCode.U));
        _suspend = _controls.Add(new ButtonAction(KeyCode.P));
        _resize = _controls.Add(new ButtonAction(KeyCode.R));
    }

    protected override void OnLoad()
    {
        FileSystemBlobSource assets = new(Path.Combine(AppContext.BaseDirectory, "Content"));
        _content = new(config => config.UseBitmapFonts(RenderingDevice, assets));
        _font = _content.Load<BitmapFont>("ui");
        _renderer = _content.Own(new Renderer2D(RenderingDevice));
        ulong.TryParse(Environment.GetEnvironmentVariable("SALIX_SAMPLE_FRAMES"), out _frameLimit);
    }

    protected override void OnFixedUpdate(in FrameTime frameTime)
    {
        _fixedUpdates++;
    }

    protected override void OnUpdate(in FrameTime frameTime)
    {
        _controls.Update(FrameInput);
        _elapsed += frameTime.DeltaSeconds;
        _frameUpdates++;

        if (_exit.Pressed)
        {
            Exit();
            return;
        }

        if (_toggleVSync.Pressed)
        {
            Context.VerticalSync = Context.VerticalSync == VerticalSyncMode.Off
                ? VerticalSyncMode.On
                : VerticalSyncMode.Off;
        }

        if (_toggleFullscreen.Pressed && Window.CanChangeMode)
        {
            Window.TrySetMode(Window.Mode == WindowMode.Windowed
                ? WindowMode.BorderlessFullscreen
                : WindowMode.Windowed);
        }

        if (_toggleTargetRate.Pressed)
        {
            Context.TargetFrameRate = Context.TargetFrameRate switch
            {
                0.0 => 30.0,
                30.0 => 60.0,
                60.0 => 120.0,
                _ => 0.0
            };
        }

        if (_toggleUnfocusedMode.Pressed)
        {
            Context.UnfocusedMode = Context.UnfocusedMode switch
            {
                UnfocusedThrottleMode.None => UnfocusedThrottleMode.CapFrameRate,
                UnfocusedThrottleMode.CapFrameRate => UnfocusedThrottleMode.PauseLoop,
                _ => UnfocusedThrottleMode.None
            };
        }

        SuspendRequested = _suspend.Pressed;

        if (_resize.Pressed && Window.Mode == WindowMode.Windowed)
        {
            _resizeIndex = (_resizeIndex + 1) % 3;
            (int width, int height) = _resizeIndex switch
            {
                1 => (720, 720),
                2 => (1280, 720),
                _ => (Width, Height)
            };
            Window.Resize(width, height);
        }
    }

    protected override void OnResume() => SuspendRequested = false;

    protected override void OnRender(in FrameTime frameTime)
    {
        int width = Window.ClientWidth;
        int height = Window.ClientHeight;
        if (width <= 0 || height <= 0)
        {
            return;
        }

        using RenderFrame frame = _renderer.BeginFrame(width, height);
        using RenderPass pass = frame.BeginPass(frame.Output, new ClearColor(0.012f, 0.018f, 0.035f, 1.0f));
        Canvas2D canvas = pass.CreateCanvas(ViewportLayout.Fit(Width, Height, width, height)).WithMaterial(Smooth);

        Label(canvas, "Hosting Lab", 32, 20, 40, Vector4.One);
        Label(canvas, "Manual frame driving  /  Live session controls", 34, 68, 20, Muted);
        DrawControls(canvas.Translated(32, 108), width, height);
        DrawActivity(canvas.Translated(576, 108));

        string footer = SuspendRequested
            ? "Suspending... the host will resume automatically."
            : "P  Suspend briefly     /     Esc  Exit";
        Label(canvas, footer, 34, 484, 22, SuspendRequested ? Amber : Muted);

        if (++_renderedFrames == _frameLimit)
        {
            Exit();
        }
    }

    private void DrawControls(Canvas2D canvas, int width, int height)
    {
        bool vsync = Context.VerticalSync != VerticalSyncMode.Off;
        string target = Context.TargetFrameRate > 0.0 ? $"{Context.TargetFrameRate:0} FPS" : "No software cap";
        string unfocused = Context.UnfocusedMode switch
        {
            UnfocusedThrottleMode.CapFrameRate => $"{Context.UnfocusedFrameRate:0} FPS cap",
            UnfocusedThrottleMode.PauseLoop => "Pause loop",
            _ => "Keep running"
        };
        string mode = Window.Mode == WindowMode.Windowed ? "Windowed" : "Borderless";
        if (!Window.CanChangeMode)
        {
            mode += " (fixed)";
        }

        canvas.Rectangle(Vector2.Zero, new(528, 352), Panel);
        Label(canvas, "Runtime controls", 24, 16, 28, Vector4.One);
        ControlRow(canvas, 62, "T", "Target FPS", target);
        ControlRow(canvas, 110, "V", "VSync", vsync ? "On" : "Off");
        ControlRow(canvas, 158, "U", "When unfocused", unfocused);
        ControlRow(canvas, 206, "F11", "Window mode", mode);
        ControlRow(canvas, 254, "R", "Client size", $"{width} x {height} px");
        string pacingHint = vsync ? "VSync overrides software frame caps."
            : Context.TargetFrameRate == 0.0 ? "GPU or display may still limit output."
            : "Target FPS caps the loop while focused.";
        Label(canvas, pacingHint, 24, 314, 20, vsync ? Amber : Muted);
    }

    private void ControlRow(Canvas2D canvas, float y, string key, string label, string value)
    {
        canvas.Rectangle(new(24, y), new(52, 34), Rule);
        float scale = 20 / _font.LineHeight;
        float keyWidth = _font.Measure(key, scale).X;
        canvas.Text(_font, key, new(50 - keyWidth * 0.5f, y + 7), Mint, scale);
        Label(canvas, label, 94, y + 5, 24, Muted);
        Label(canvas, value, 302, y + 5, 24, Vector4.One);
    }

    private void DrawActivity(Canvas2D canvas)
    {
        canvas.Rectangle(Vector2.Zero, new(352, 352), Panel);
        Label(canvas, "Session activity", 24, 16, 28, Vector4.One);

        float time = (float)_elapsed;
        Vector2 center = new(176 + MathF.Sin(time) * 88, 130 + MathF.Cos(time * 1.7f) * 30);
        Canvas2D marker = canvas.Translated(center).Rotated(time);
        marker.Rectangle(new(-29, -29), new(58), Mint);
        marker.Rectangle(new(-14, -14), new(28), Panel);

        Label(canvas, $"Fixed updates  /  {Context.FixedUpdateRate:0} Hz", 24, 222, 22, Muted);
        Bar(canvas, 252, (_fixedUpdates % 60) / 60.0f, Mint);
        Label(canvas, "Frame updates", 24, 280, 22, Muted);
        Bar(canvas, 310, (_frameUpdates % 120) / 120.0f, Amber);
    }

    private static void Bar(Canvas2D canvas, float y, float fraction, Vector4 color)
    {
        canvas.Rectangle(new(24, y), new(304, 8), Rule);
        canvas.Rectangle(new(24, y), new(304 * fraction, 8), color);
    }

    private void Label(Canvas2D canvas, string text, float x, float y, float height, Vector4 color)
        => canvas.Text(_font, text, new(x, y), color, height / _font.LineHeight);

    protected override void OnUnload() => _content?.Dispose();
}
