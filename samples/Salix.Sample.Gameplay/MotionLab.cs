using System.Numerics;
using Salix.Actions;
using Salix.Gameplay;
using Salix.Rendering;
using Salix.Resource;

namespace Salix.Sample.Gameplay;

internal sealed class MotionLab : IGameApplication
{
    internal const int Width = 960;
    internal const int Height = 540;

    private readonly InputActions _controls = new();
    private readonly ButtonAction _toggle;
    private readonly ButtonAction _pause;
    private readonly ButtonAction _exit;
    private Timeline _playhead = new(1.8f, PlaybackMode.PingPongLoop);
    private Interval _beat = new(0.35f);
    private Tween _flash = new(0.3f, Ease.QuadOut);
    private Tween<Vector2> _tray = Tween.FromTo(new Vector2(960, 370), new Vector2(400, 370), 0.65f, Ease.SineInOut);
    private Countdown _hold = new(3);
    private int _step;

    private ContentManager<string>? _content;
    private Renderer2D _renderer = null!;
    private BitmapFont _font = null!;
    private ulong _frameLimit;
    private ulong _frames;

    public MotionLab()
    {
        _toggle = _controls.Add(new ButtonAction(KeyCode.Space, MouseButton.Left));
        _pause = _controls.Add(new ButtonAction(KeyCode.P));
        _exit = _controls.Add(new ButtonAction(KeyCode.Escape));
    }

    public void OnLoad(SalixContext context)
    {
        FileSystemBlobSource assets = new(Path.Combine(AppContext.BaseDirectory, "Content"));
        _content = new(config => config.UseBitmapFonts(context.RenderingDevice, assets));
        _font = _content.Load<BitmapFont>("ui");
        _renderer = _content.Own(new Renderer2D(context.RenderingDevice));
        ulong.TryParse(Environment.GetEnvironmentVariable("SALIX_SAMPLE_FRAMES"), out _frameLimit);
        _playhead.Start();
        _flash.Start();
        _tray.PlayForward();
    }

    public void OnUpdate(SalixContext context, in FrameTime frameTime)
    {
        _controls.Update(context.FrameInput);
        if (_exit.Pressed || (_frameLimit > 0 && _frames >= _frameLimit)) context.Exit();

        float dt = (float)frameTime.DeltaSeconds;
        if (_pause.Pressed)
        {
            if (_playhead.IsPaused) _playhead.Resume();
            else _playhead.Pause();
        }
        _playhead.Update(dt);

        int beats = _beat.Update(dt);
        if (beats > 0)
        {
            _step = (_step + beats) % 8;
            _flash.Start();
        }
        _flash.Update(dt);

        if (_toggle.Pressed)
        {
            if (_hold.IsRunning || (_tray.IsRunning && !_tray.IsReversed))
            {
                _hold.Stop();
                _tray.PlayBackward();
            }
            else _tray.PlayForward();
        }
        if (_hold.Update(dt)) _tray.PlayBackward();
        if (_tray.Update(dt) && !_tray.IsReversed) _hold.Start();
    }

    private static readonly Material2D Smooth = Material2D.Default.WithSampler(SamplerState.LinearClamp);
    private static readonly Vector4 Card = new(0.021f, 0.031f, 0.059f, 1);
    private static readonly Vector4 Rule = new(0.082f, 0.112f, 0.17f, 1);
    private static readonly Vector4 Muted = new(0.44f, 0.54f, 0.68f, 1);
    private static readonly Vector4 Mint = new(0.13f, 0.92f, 0.66f, 1);
    private static readonly Vector4 Gold = new(1, 0.58f, 0.12f, 1);
    private static readonly Vector4 Lilac = new(0.55f, 0.39f, 1, 1);

    public void OnRender(SalixContext context, in FrameTime frameTime)
    {
        int width = context.Window.ClientWidth;
        int height = context.Window.ClientHeight;
        if (width <= 0 || height <= 0) return;
        using RenderFrame frame = _renderer.BeginFrame(width, height);
        using RenderPass pass = frame.BeginPass(frame.Output, new ClearColor(0.007f, 0.011f, 0.024f, 1));
        Canvas2D canvas = pass.CreateCanvas(ViewportLayout.Fit(Width, Height, width, height)).WithMaterial(Smooth);
        Label(canvas, "Motion lab", 40, 22, 44, Vector4.One);
        Label(canvas, _playhead.IsPaused ? "P   Resume curves" : "P   Pause curves", 384, 36, 20, Mint);
        Label(canvas, "SPACE / CLICK   Toggle tray       ESC   Exit", 570, 36, 20, Muted);

        Curve(canvas.Translated(40, 96), "SineInOut", Ease.SineInOut, Mint);
        Curve(canvas.Translated(340, 96), "BackOut", Ease.BackOut, Lilac);
        Curve(canvas.Translated(640, 96), "BounceOut", Ease.BounceOut, Gold);

        canvas.Rectangle(new(40, 370), new(340, 130), Card);
        Label(canvas, "Interval  /  Tween", 68, 390, 24, Vector4.One);
        for (int i = 0; i < 8; i++)
        {
            float heightOfBar = i == _step ? 40 - 24 * _flash.Eased : 16;
            canvas.Rectangle(new(70 + 36 * i, 452 - heightOfBar / 2), new(26, heightOfBar), i == _step ? Gold : Rule);
        }

        Label(canvas, "Press SPACE to open the tray", 430, 420, 25, Muted);
        Canvas2D tray = canvas.Translated(_tray.Value);
        tray.Rectangle(Vector2.Zero, new(520, 130), Lilac);
        Label(tray, "Tween<Vector2>  /  Countdown", 28, 18, 25, Card);
        Label(tray, "Auto-closes in 3s. Toggle mid-slide to reverse.", 28, 50, 20, Card);
        tray.Rectangle(new(28, 93), new(464, 8), Vector4.One);
        if (_hold.IsRunning) tray.Rectangle(new(28, 93), new(464 * (1 - _hold.Progress), 8), Card);
        _frames++;
    }

    private void Curve(Canvas2D canvas, string name, Easing ease, Vector4 color)
    {
        canvas.Rectangle(Vector2.Zero, new(280, 250), Card);
        Label(canvas, name, 26, 16, 26, color);
        for (int i = 0; i <= 4; i++)
        {
            canvas.Line(new(28, 78 + 30 * i), new(252, 78 + 30 * i), Rule);
            canvas.Line(new(28 + 56 * i, 78), new(28 + 56 * i, 198), Rule);
        }
        Vector2 Point(float t) => new(28 + 224 * t, 198 - 120 * ease(t));
        Vector2 previous = Point(0);
        for (int i = 1; i <= 80; i++)
        {
            Vector2 point = Point(i / 80f);
            canvas.Line(previous, point, color, 2);
            previous = point;
        }
        Vector2 marker = Point(_playhead.Progress);
        canvas.Line(new(marker.X, 62), new(marker.X, 206), Muted);
        canvas.Rectangle(marker - new Vector2(6), new(12), Vector4.One);
        canvas.Rectangle(new(28, 220), new(224 * ease(_playhead.Progress), 6), color);
    }

    private void Label(Canvas2D canvas, string text, float x, float y, float height, Vector4 color)
        => canvas.Text(_font, text, new Vector2(x, y), color, height / _font.LineHeight);

    public void OnFixedUpdate(SalixContext context, in FrameTime frameTime) { }
    public void OnResize(SalixContext context, int width, int height) { }
    public void OnUnload(SalixContext context) => _content?.Dispose();
}
