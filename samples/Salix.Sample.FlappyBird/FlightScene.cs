using Salix.Actions;
using Salix.EC;
using Salix.Rendering;
using Salix.Resource;

namespace Salix.Sample.FlappyBird;

internal sealed class FlightScene : Scene
{
    public const int DesignWidth = 480;
    public const int DesignHeight = 720;
    public const float GroundHeight = 100f;
    public const float GroundTop = DesignHeight - GroundHeight;
    public const float ScrollSpeed = 170f;
    private const float RestartCooldown = 0.6f;
    private static readonly DrawChannel Hud = new();

    private readonly Renderer2D _renderer;
    private readonly FlightControls _controls = new();
    private readonly Bird _bird = new() { Order = 2 };
    private readonly PipeSpawner _spawner = new();
    private readonly ulong _frameLimit;
    private readonly ulong _screenshotFrame;
    private readonly string? _screenshotPath;
    private ulong _renderedFrames;
    private bool _screenshotRequested;
    private float _gameOverTimer;

    public FlightArt Art { get; }
    public GameState State { get; private set; } = GameState.Ready;
    public int Score { get; private set; }
    public int BestScore { get; private set; }
    public float RenderTime { get; private set; }

    public FlightScene(Renderer2D renderer, FlightArt art)
    {
        _renderer = renderer;
        Art = art;
        ulong.TryParse(Environment.GetEnvironmentVariable("SALIX_SAMPLE_FRAMES"), out _frameLimit);
        ulong.TryParse(Environment.GetEnvironmentVariable("SALIX_SCREENSHOT_FRAME"), out _screenshotFrame);
        _screenshotPath = Environment.GetEnvironmentVariable("SALIX_SCREENSHOT_PATH");
    }

    protected override void OnBegin()
    {
        Add(_spawner);
        Add(new Background { Order = -1 });
        Add(new Ground { Order = 1 });
        Add(_bird);
        Add(new FlightHud { DrawChannel = Hud });
    }

    protected override void OnFixedUpdate(in UpdateContext context)
    {
        UpdateMembers(context);
        if (State == GameState.GameOver)
        {
            _gameOverTimer += context.DeltaTimeF;
            return;
        }

        if (State != GameState.Playing)
        {
            return;
        }

        bool hit = _bird.OnGround;
        foreach (Pipe pipe in GetEntities<Pipe>())
        {
            if (pipe.TryScore(_bird.Position.X))
            {
                Score++;
                BestScore = Math.Max(BestScore, Score);
            }

            hit |= _bird.Hits(pipe);
        }

        if (hit)
        {
            State = GameState.GameOver;
            _gameOverTimer = 0f;
            _bird.StopRising();
        }
    }

    protected override void OnUpdate(in UpdateContext context)
    {
        InputContext input = context.Input;
        _controls.Update(input);
        if (_controls.Exit.Pressed || (_frameLimit > 0 && _renderedFrames >= _frameLimit))
        {
            Game.Context.Exit();
            return;
        }

        if (_controls.Screenshot.Pressed)
        {
            _screenshotRequested = true;
        }

        if (_controls.Flap.Pressed)
        {
            switch (State)
            {
            case GameState.Ready:
            case GameState.GameOver when _gameOverTimer >= RestartCooldown:
                State = GameState.Playing;
                Score = 0;
                _spawner.Reset();
                _bird.Start();
                break;
            case GameState.Playing:
                _bird.Flap();
                break;
            }
        }
    }

    protected override void OnRender(in FrameTime frameTime)
    {
        SalixContext context = Game.Context;
        int width = context.Window.ClientWidth;
        int height = context.Window.ClientHeight;

        if (width <= 0 || height <= 0)
        {
            return;
        }

        ViewportLayout layout = ViewportLayout.Fit(DesignWidth, DesignHeight, width, height);
        using (RenderFrame frame = _renderer.BeginFrame(width, height))
        using (RenderPass pass = frame.BeginPass(frame.Output, new ClearColor(0.02f, 0.03f, 0.05f, 1.0f)))
        {
            Canvas2D canvas = pass.CreateCanvas(layout);
            RenderTime = (float)frameTime.TotalSeconds;
            this.Draw2D(canvas);
            this.Draw2D(canvas, Hud);
        }

        _renderedFrames++;

        if (_screenshotRequested || (_screenshotFrame > 0 && _renderedFrames == _screenshotFrame))
        {
            _screenshotRequested = false;
            SaveScreenshot(context);

            if (_screenshotFrame > 0)
            {
                context.Exit();
            }
        }
    }

    private void SaveScreenshot(SalixContext context)
    {
        int width = context.Window.ClientWidth;
        int height = context.Window.ClientHeight;
        byte[] pixels = context.RenderingDevice.CaptureBackbuffer(width, height);

        string path = _screenshotPath ?? $"flappy-{DateTime.Now:yyyyMMdd-HHmmss}.png";
        ScreenshotWriter.WritePng(path, width, height, pixels);

        Console.WriteLine($"Screenshot saved: {Path.GetFullPath(path)}");
    }
}

