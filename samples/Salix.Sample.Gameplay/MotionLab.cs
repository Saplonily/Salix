using System.Drawing;
using System.Numerics;
using Salix.Actions;
using Salix.Gameplay;
using Salix.IO;
using Salix.Rendering;
using Salix.Resource;

namespace Salix.Sample.Gameplay;

public sealed class MotionLab : Game
{
    public const int Width = 960;
    public const int Height = 540;
    private const int PortraitWidth = 480;
    private const int PortraitHeight = 930;

    private readonly InputActions _controls = new();
    private readonly ButtonAction _toggle;
    private readonly ButtonAction _pause;
    private readonly ButtonAction _exit;
    private readonly IBlobSource<string> _assets;
    private Timeline _playhead = new(1.8f, PlaybackMode.PingPongLoop);
    private Interval _beat = new(0.35f);
    private Tween _flash = new(0.3f, Ease.QuadOut);
    private Tween<Vector2> _tray = Tween.FromTo(Vector2.UnitX, Vector2.Zero, 0.65f, Ease.SineInOut);
    private Countdown _hold = new(3);
    private int _step;

    private ContentManager<string>? _content;
    private Renderer2D _renderer = null!;
    private BitmapFont _font = null!;
    private ulong _frameLimit;
    private ulong _frames;
    private ViewportLayout _layout;
    private bool _portrait;

    private RectangleF PauseBounds => _portrait ? new(272, 22, 184, 48) : new(372, 24, 180, 48);
    private RectangleF TrayBounds => _portrait ? new(24, 782, 432, 124) : new(400, 370, 520, 130);

    public MotionLab(IBlobSource<string> assets)
    {
        _assets = assets;
        _toggle = _controls.Add(new ButtonAction(KeyCode.Space));
        _pause = _controls.Add(new ButtonAction(KeyCode.P));
        _exit = _controls.Add(new ButtonAction(KeyCode.Escape));
    }

    protected override void OnLoad()
    {
        _content = new(config => config.UseBitmapFonts(RenderingDevice, _assets));
        _font = _content.Load<BitmapFont>("ui");
        _renderer = _content.Own(new Renderer2D(RenderingDevice));
        ulong.TryParse(Environment.GetEnvironmentVariable("SALIX_SAMPLE_FRAMES"), out _frameLimit);
        _playhead.Start();
        _flash.Start();
        _tray.PlayForward();
    }

    protected override void OnUpdate(in FrameTime frameTime)
    {
        Rectangle safeArea = Window.SafeArea;
        if (safeArea.Width <= 0 || safeArea.Height <= 0) return;
        _portrait = safeArea.Height > safeArea.Width;
        _layout = ViewportLayout.Fit(_portrait ? PortraitWidth : Width, _portrait ? PortraitHeight : Height, safeArea);
        InputContext input = FrameInput.Transformed(_layout.InverseTransform);
        _controls.Update(input);
        bool toggle = _toggle.Pressed;
        bool pause = _pause.Pressed;
        RectangleF pauseBounds = PauseBounds;
        foreach (PointerEvent sample in input.PointerEvents)
        {
            if (sample.Kind == PointerEventKind.Down && sample.Button == MouseButton.Left &&
                !pauseBounds.Contains(sample.Position.X, sample.Position.Y)) toggle = true;
        }
        foreach (PointerContact contact in input.PointerContacts.Ended)
        {
            if (!contact.Released) continue;
            if ((contact.Pointer.IsTouch || contact.Button == MouseButton.Left) && Tapped(contact, pauseBounds)) pause = true;
            else if (contact.Pointer.IsTouch && Tapped(contact, TrayBounds)) toggle = true;
        }
        if (_exit.Pressed || (_frameLimit > 0 && _frames >= _frameLimit)) Exit();

        float dt = (float)frameTime.DeltaSeconds;
        if (pause)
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

        if (toggle)
        {
            ToggleTray();
        }
        if (_hold.Update(dt)) _tray.Play(false);
        if (_tray.Update(dt) && !_tray.IsReversed) _hold.Start();
    }

    private static readonly CanvasMaterial Smooth = CanvasMaterial.Default.WithSampler(SamplerState.LinearClamp);
    private static readonly Color Card = new(0.021f, 0.031f, 0.059f, 1);
    private static readonly Color Rule = new(0.082f, 0.112f, 0.17f, 1);
    private static readonly Color Muted = new(0.44f, 0.54f, 0.68f, 1);
    private static readonly Color Mint = new(0.13f, 0.92f, 0.66f, 1);
    private static readonly Color Gold = new(1, 0.58f, 0.12f, 1);
    private static readonly Color Lilac = new(0.55f, 0.39f, 1, 1);

    protected override void OnRender(in FrameTime frameTime)
    {
        int width = Window.ClientWidth;
        int height = Window.ClientHeight;
        if (width <= 0 || height <= 0) return;
        if (Window.SafeArea.Width <= 0 || Window.SafeArea.Height <= 0) return;
        using RenderFrame frame = _renderer.BeginFrame(width, height);
        using RenderPass pass = frame.BeginPass(frame.Output, new ClearColor(0.007f, 0.011f, 0.024f, 1));
        Canvas2D canvas = pass.CreateCanvas(_layout).WithMaterial(Smooth);
        Label(canvas, "Motion lab", _portrait ? 24 : 40, 22, 44, Color.White);
        RectangleF pause = PauseBounds;
        canvas.RectangleOutline(pause, Rule, 1);
        string pauseLabel = (_portrait, _playhead.IsPaused) switch
        {
            (true, true) => "Resume curves",
            (true, false) => "Pause curves",
            (false, true) => "P   Resume curves",
            _ => "P   Pause curves"
        };
        Label(canvas, pauseLabel, pause.X + 12, pause.Y + 12, 20, Mint);

        if (_portrait)
        {
            Vector2 size = new(432, 168);
            Curve(canvas.Translated(24, 84), size, "SineInOut", Ease.SineInOut, Mint);
            Curve(canvas.Translated(24, 268), size, "BackOut", Ease.BackOut, Lilac);
            Curve(canvas.Translated(24, 452), size, "BounceOut", Ease.BounceOut, Gold);
            DrawInterval(canvas.Translated(24, 636), 432);
        }
        else
        {
            Label(canvas, "SPACE / CLICK / TAP   Toggle tray", 570, 36, 20, Muted);
            Vector2 size = new(280, 250);
            Curve(canvas.Translated(40, 96), size, "SineInOut", Ease.SineInOut, Mint);
            Curve(canvas.Translated(340, 96), size, "BackOut", Ease.BackOut, Lilac);
            Curve(canvas.Translated(640, 96), size, "BounceOut", Ease.BounceOut, Gold);
            DrawInterval(canvas.Translated(40, 370), 340);
        }

        DrawTray(canvas);
        _frames++;
    }

    private void DrawInterval(Canvas2D canvas, float width)
    {
        canvas.Rectangle(Vector2.Zero, new(width, 130), Card);
        Label(canvas, "Interval  /  Tween", 28, 20, 24, Color.White);
        float spacing = (width - 52) / 8;
        for (int i = 0; i < 8; i++)
        {
            float heightOfBar = i == _step ? 40 - 24 * _flash.Eased : 16;
            canvas.Rectangle(new(30 + spacing * i, 82 - heightOfBar / 2), new(spacing - 10, heightOfBar), i == _step ? Gold : Rule);
        }
    }

    private void DrawTray(Canvas2D canvas)
    {
        RectangleF bounds = TrayBounds;
        if (_portrait)
        {
            canvas.Rectangle(bounds, Card);
            canvas = canvas.Clipped(bounds);
        }
        Label(canvas, _portrait ? "Tap to open the tray" : "Open the tray", bounds.X + 30, bounds.Y + 50, 25, Muted);
        int designWidth = _portrait ? PortraitWidth : Width;
        Canvas2D tray = canvas.Translated(bounds.X + (designWidth - bounds.X) * _tray.Value.X, bounds.Y);
        tray.Rectangle(Vector2.Zero, new(bounds.Width, bounds.Height), Lilac);
        Label(tray, "Tween<Vector2>  /  Countdown", 28, 18, 25, Card);
        Label(tray, _portrait ? "Auto-closes in 3s. Tap to reverse." : "Auto-closes in 3s. Toggle mid-slide to reverse.", 28, 50, 20, Card);
        float progressWidth = bounds.Width - 56;
        tray.Rectangle(new(28, 93), new(progressWidth, 8), Color.White);
        if (_hold.IsRunning) tray.Rectangle(new(28, 93), new(progressWidth * (1 - _hold.Progress), 8), Card);
    }

    private void Curve(Canvas2D canvas, Vector2 size, string name, Easing ease, Color color)
    {
        canvas.Rectangle(Vector2.Zero, size, Card);
        Label(canvas, name, 26, 16, 26, color);
        float left = size.X * 0.1f;
        float plotWidth = size.X - 2 * left;
        float verticalScale = size.Y / 250;
        float top = 78 * verticalScale;
        float bottom = 198 * verticalScale;
        for (int i = 0; i <= 4; i++)
        {
            float x = left + plotWidth * i / 4;
            float y = top + (bottom - top) * i / 4;
            canvas.Line(new(left, y), new(left + plotWidth, y), Rule);
            canvas.Line(new(x, top), new(x, bottom), Rule);
        }
        Vector2 Point(float t) => new(left + plotWidth * t, bottom - (bottom - top) * ease(t));
        Vector2 previous = Point(0);
        for (int i = 1; i <= 80; i++)
        {
            Vector2 point = Point(i / 80f);
            canvas.Line(previous, point, color, 2);
            previous = point;
        }
        Vector2 marker = Point(_playhead.Progress);
        canvas.Line(new(marker.X, 62 * verticalScale), new(marker.X, 206 * verticalScale), Muted);
        canvas.Rectangle(marker - new Vector2(6), new(12), Color.White);
        canvas.Rectangle(new(left, 220 * verticalScale), new(plotWidth * ease(_playhead.Progress), 6), color);
    }

    private void Label(Canvas2D canvas, string text, float x, float y, float height, Color color)
        => canvas.Text(_font, text, new Vector2(x, y), color, height / _font.LineHeight);

    private void ToggleTray()
    {
        if (_hold.IsRunning || (_tray.IsRunning && !_tray.IsReversed))
        {
            _hold.Stop();
            _tray.Play(false);
        }
        else _tray.Play(true);
    }

    private static bool Tapped(PointerContact contact, RectangleF bounds) =>
        bounds.Contains(contact.StartPosition.X, contact.StartPosition.Y) &&
        bounds.Contains(contact.Position.X, contact.Position.Y);

    protected override void OnUnload() => _content?.Dispose();
}
