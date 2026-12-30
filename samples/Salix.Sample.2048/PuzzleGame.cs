using System.Numerics;
using Salix.Actions;
using Salix.Rendering;
using Salix.Resource;

namespace Salix.Sample2048;

internal sealed class PuzzleGame : IGameApplication
{
    internal const string AssetPrefix = "Content/";
    private const float SpawnDuration = 0.16f;
    private readonly Board _board = new(new Random());
    private readonly PuzzleControls _controls = new();
    private Renderer2D _renderer = null!;
    private ContentManager<string> _content = null!;
    private GameView _view = null!;
    private Scene _scene = Scene.Title;
    private long _bestScore;
    private float _spawnTime;
    private ulong _frameLimit;
    private ulong _renderedFrames;

    public void OnLoad(SalixContext context)
    {
        RenderingDevice device = context.RenderingDevice;
        EmbeddedResourceBlobSource source = new(typeof(PuzzleGame).Assembly, AssetPrefix);
        _content = new(config => config.UseRendering2D(device, source));
        SpriteSet sprites = _content.Load<SpriteSet>("sprites");
        Dictionary<int, BitmapFont> fonts = [];
        foreach (int size in GameView.FontSizes)
        {
            fonts.Add(size, _content.Load<BitmapFont>($"ui-{size}"));
        }

        _renderer = _content.Own(new Renderer2D(device));
        _view = new GameView(sprites, fonts);
        ulong.TryParse(Environment.GetEnvironmentVariable("SALIX_SAMPLE_FRAMES"), out _frameLimit);
    }

    public void OnUpdate(SalixContext context, in FrameTime frameTime)
    {
        InputContext input = context.FrameInput;
        _controls.Update(input);
        if (_controls.Exit.Pressed || (_frameLimit > 0 && _renderedFrames >= _frameLimit))
        {
            context.Exit();
            return;
        }

        _spawnTime = MathF.Max(0, _spawnTime - (float)frameTime.DeltaSeconds);
        if (context.Window.ClientWidth <= 0 || context.Window.ClientHeight <= 0)
        {
            return;
        }

        ViewportLayout layout = ViewportLayout.Fit(GameView.DesignWidth, GameView.DesignHeight,
            context.Window.ClientWidth, context.Window.ClientHeight);
        bool clicked = _controls.Click.Pressed
            && layout.TryToLogical(input.MousePosition, out Vector2 pointer)
            && GameView.ActionBounds(_scene).Contains(pointer);
        if (_scene != Scene.Playing)
        {
            if (clicked || _controls.Confirm.Pressed)
            {
                if (_scene == Scene.Won)
                {
                    _scene = _board.CanMove ? Scene.Playing : Scene.GameOver;
                }
                else
                {
                    StartGame();
                }
            }

            return;
        }

        if (clicked || _controls.Restart.Pressed)
        {
            StartGame();
            return;
        }

        MoveDirection? direction = _controls switch
        {
            { Left.Pressed: true } => MoveDirection.Left,
            { Right.Pressed: true } => MoveDirection.Right,
            { Up.Pressed: true } => MoveDirection.Up,
            { Down.Pressed: true } => MoveDirection.Down,
            _ => null
        };
        if (direction is MoveDirection move)
        {
            bool alreadyWon = _board.HasWon;
            if (_board.Move(move))
            {
                _bestScore = Math.Max(_bestScore, _board.Score);
                _spawnTime = SpawnDuration;
                if (!alreadyWon && _board.HasWon)
                {
                    _scene = Scene.Won;
                }
                else if (!_board.CanMove)
                {
                    _scene = Scene.GameOver;
                }
            }
        }
    }

    public void OnRender(SalixContext context, in FrameTime frameTime)
    {
        int width = context.Window.ClientWidth;
        int height = context.Window.ClientHeight;
        if (width <= 0 || height <= 0)
        {
            return;
        }

        ViewportLayout layout = ViewportLayout.Fit(GameView.DesignWidth, GameView.DesignHeight, width, height);
        using RenderFrame frame = _renderer.BeginFrame(width, height);
        using RenderPass pass = frame.BeginPass(frame.Output, new ClearColor(0.018f, 0.037f, 0.037f, 1));
        _view.Draw(pass.CreateCanvas(layout), _scene, _board, _bestScore, _spawnTime / SpawnDuration,
            layout.ToLogical(context.Input.MousePosition));
        _renderedFrames++;
    }

    public void OnFixedUpdate(SalixContext context, in FrameTime frameTime) { }
    public void OnResize(SalixContext context, int width, int height) { }

    public void OnUnload(SalixContext context) => _content?.Dispose();

    private void StartGame()
    {
        _board.Reset();
        _spawnTime = 0;
        _scene = Scene.Playing;
    }
}
