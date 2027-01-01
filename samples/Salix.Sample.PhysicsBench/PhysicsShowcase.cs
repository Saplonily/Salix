using System.Diagnostics;
using System.Numerics;
using Salix.Actions;
using Salix.Rendering;
using Salix.Resource;

namespace Salix.Sample.PhysicsBench;

internal sealed class PhysicsShowcase : Game
{
    internal const int Width = 1120;
    internal const int Height = 700;
    internal const int FixedRate = 120;

    private static readonly int[] BodyPresets = [1_000, 5_000, 10_000, 25_000, 50_000, 100_000];
    private static readonly Vector4[] ParticleColors =
    [
        new(0.12f, 0.65f, 0.85f, 1), new(0.22f, 0.81f, 0.61f, 1),
        new(0.47f, 0.32f, 0.83f, 1), new(0.93f, 0.51f, 0.21f, 1)
    ];
    private static readonly Vector4 Muted = new(0.45f, 0.57f, 0.70f, 1);
    private static readonly Vector4 Mint = new(0.22f, 0.9f, 0.72f, 1);
    private static readonly Vector4 Panel = new(0.024f, 0.038f, 0.063f, 1);
    private static readonly CanvasMaterial SmoothText = CanvasMaterial.Default.WithSampler(SamplerState.LinearClamp);

    private readonly ParticleField _field = new(BodyPresets[^1]);
    private readonly InputActions _controls = new();
    private readonly ButtonAction _decrease;
    private readonly ButtonAction _increase;
    private readonly ButtonAction _pause;
    private readonly ButtonAction _draw;
    private readonly ButtonAction _reset;
    private readonly ButtonAction _vsync;
    private readonly ButtonAction _exit;
    private ContentManager<string>? _content;
    private BitmapFont _font = null!;
    private Renderer2D _renderer = null!;
    private int _preset;
    private bool _paused;
    private bool _drawBodies = true;
    private ulong _frameLimit;
    private ulong _renderedFrames;

    private long _sampleStart;
    private long _physicsTicks;
    private long _drawTicks;
    private int _sampleSteps;
    private int _sampleFrames;
    private string _fps = "Sampling...";
    private string _physics = "Sampling...";
    private string _submission = "Sampling...";
    private string _bodies = "";
    private string _status = "";

    public PhysicsShowcase(int bodyCount)
    {
        _preset = FindPreset(bodyCount);
        _decrease = _controls.Add(new ButtonAction(KeyCode.Left));
        _increase = _controls.Add(new ButtonAction(KeyCode.Right));
        _pause = _controls.Add(new ButtonAction(KeyCode.Space));
        _draw = _controls.Add(new ButtonAction(KeyCode.D));
        _reset = _controls.Add(new ButtonAction(KeyCode.R));
        _vsync = _controls.Add(new ButtonAction(KeyCode.V));
        _exit = _controls.Add(new ButtonAction(KeyCode.Escape));
    }

    internal static int FindPreset(int bodyCount) => Array.IndexOf(BodyPresets, bodyCount);

    protected override void OnLoad()
    {
        FileSystemBlobSource assets = new(Path.Combine(AppContext.BaseDirectory, "Content"));
        _content = new(config => config.UseBitmapFonts(RenderingDevice, assets));
        _font = _content.Load<BitmapFont>("ui");
        _renderer = _content.Own(new Renderer2D(RenderingDevice));
        ulong.TryParse(Environment.GetEnvironmentVariable("SALIX_SAMPLE_FRAMES"), out _frameLimit);
        ResetField();
        ResetMetrics();
    }

    protected override void OnFixedUpdate(in FrameTime frameTime)
    {
        if (_paused)
        {
            return;
        }

        long start = Stopwatch.GetTimestamp();
        _field.Step((float)frameTime.DeltaSeconds);
        _physicsTicks += Stopwatch.GetTimestamp() - start;
        _sampleSteps++;
    }

    protected override void OnUpdate(in FrameTime frameTime)
    {
        _controls.Update(FrameInput);
        if (_exit.Pressed)
        {
            Exit();
            return;
        }

        int direction = (_increase.Pressed ? 1 : 0) - (_decrease.Pressed ? 1 : 0);
        int preset = Math.Clamp(_preset + direction, 0, BodyPresets.Length - 1);
        bool reset = _reset.Pressed || preset != _preset;
        if (reset)
        {
            _preset = preset;
            ResetField();
        }
        if (_pause.Pressed) _paused = !_paused;
        if (_draw.Pressed) _drawBodies = !_drawBodies;
        if (_vsync.Pressed)
        {
            Context.VerticalSync = Context.VerticalSync == VerticalSyncMode.Off ? VerticalSyncMode.On : VerticalSyncMode.Off;
        }
        if (reset || _pause.Pressed || _draw.Pressed || _vsync.Pressed)
        {
            ResetMetrics();
        }
    }

    protected override void OnRender(in FrameTime frameTime)
    {
        long start = Stopwatch.GetTimestamp();
        DrawFrame();
        long end = Stopwatch.GetTimestamp();
        _drawTicks += end - start;
        _sampleFrames++;
        double seconds = Stopwatch.GetElapsedTime(_sampleStart, end).TotalSeconds;
        if (seconds >= 0.5)
        {
            _fps = $"{_sampleFrames / seconds:0.0} FPS  /  {1000 * seconds / _sampleFrames:0.00} ms";
            _physics = _sampleSteps > 0
                ? $"{Milliseconds(_physicsTicks) / _sampleSteps:0.000} ms  /  {_sampleSteps / seconds:0} steps/s"
                : "No steps";
            _submission = $"{Milliseconds(_drawTicks) / _sampleFrames:0.00} ms";
            BeginSample(end);
        }

        if (++_renderedFrames == _frameLimit)
        {
            Exit();
        }
    }

    protected override void OnUnload() => _content?.Dispose();

    private void ResetField()
    {
        int count = BodyPresets[_preset];
        _field.Reset(count);
        _bodies = count.ToString("N0");
    }

    private void ResetMetrics()
    {
        _status = $"Simulation: {(_paused ? "paused" : "running")}    Bodies drawn: {(_drawBodies ? "on" : "off")}    VSync: {Context.VerticalSync}";
        _fps = _physics = _submission = "Sampling...";
        BeginSample(Stopwatch.GetTimestamp());
    }

    private void BeginSample(long timestamp)
    {
        _sampleStart = timestamp;
        _sampleFrames = _sampleSteps = 0;
        _drawTicks = _physicsTicks = 0;
    }

    private static double Milliseconds(long ticks) => ticks * 1000.0 / Stopwatch.Frequency;

    private void DrawFrame()
    {
        int width = Window.ClientWidth;
        int height = Window.ClientHeight;
        using RenderFrame frame = _renderer.BeginFrame(width, height);
        using RenderPass pass = frame.BeginPass(frame.Output, new ClearColor(0.007f, 0.012f, 0.022f, 1));
        Canvas2D canvas = pass.CreateCanvas(ViewportLayout.Fit(Width, Height, width, height));
        Canvas2D arena = canvas.Translated(24, 152);
        arena.Rectangle(Vector2.Zero, new(ParticleField.Width, ParticleField.Height), Panel);
        if (_drawBodies)
        {
            ReadOnlySpan<Vector2> positions = _field.Positions;
            Vector2 size = new(ParticleField.Side);
            for (int i = 0; i < positions.Length; i++)
            {
                arena.Rectangle(positions[i], size, ParticleColors[i % ParticleColors.Length]);
            }
        }

        Canvas2D text = canvas.WithMaterial(SmoothText);
        Label(text, "Physics Bench", 24, 14, 36, Vector4.One);
        Label(text, _status, 442, 30, 21, Muted);
        Metric(text, "Bodies", _bodies, 24);
        Metric(text, "Frame rate", _fps, 246);
        Metric(text, "Physics / step", _paused ? "Paused" : _physics, 526);
        Metric(text, "CPU draw / frame", _submission, 850);
        Label(text, "LEFT / RIGHT  Count     SPACE  Pause     D  Draw bodies     R  Reset     V  VSync     ESC  Exit", 24, 658, 22, Muted);
    }

    private void Metric(Canvas2D canvas, string label, string value, float x)
    {
        Label(canvas, label, x, 68, 22, Muted);
        Label(canvas, value, x, 98, 27, Mint);
    }

    private void Label(Canvas2D canvas, string text, float x, float y, float height, Vector4 color)
        => canvas.Text(_font, text, new(x, y), color, height / _font.LineHeight);
}
