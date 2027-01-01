using System.Numerics;
using Salix.Actions;
using Salix.IO;
using Salix.Rendering;
using Salix.Resource;

namespace Salix.Sample2048;

public sealed class PuzzleGame : Game
{
    private const float SpawnDuration = 0.16f;
    private readonly IBlobSource<string> _assets;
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

    public static (int Width, int Height) DefaultWindowSize =>
        ((int)(GameView.DesignWidth * GameView.DefaultScale), (int)(GameView.DesignHeight * GameView.DefaultScale));

    public PuzzleGame(IBlobSource<string> assets)
    {
        _assets = assets;
    }

    protected override void OnLoad()
    {
        RenderingDevice device = RenderingDevice;
        _content = new(config => config.UseRendering2D(device, _assets));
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

    protected override void OnUpdate(in FrameTime frameTime)
    {
        InputContext input = FrameInput;
        _controls.Update(input);
        if (_controls.Exit.Pressed || (_frameLimit > 0 && _renderedFrames >= _frameLimit))
        {
            Exit();
            return;
        }

        _spawnTime = MathF.Max(0, _spawnTime - (float)frameTime.DeltaSeconds);
        if (Window.ClientWidth <= 0 || Window.ClientHeight <= 0)
        {
            return;
        }

        ViewportLayout layout = ViewportLayout.Fit(GameView.DesignWidth, GameView.DesignHeight,
            Window.ClientWidth, Window.ClientHeight);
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

    protected override void OnRender(in FrameTime frameTime)
    {
        int width = Window.ClientWidth;
        int height = Window.ClientHeight;
        if (width <= 0 || height <= 0)
        {
            return;
        }

        ViewportLayout layout = ViewportLayout.Fit(GameView.DesignWidth, GameView.DesignHeight, width, height);
        using RenderFrame frame = _renderer.BeginFrame(width, height);
        using RenderPass pass = frame.BeginPass(frame.Output, new ClearColor(0.018f, 0.037f, 0.037f, 1));
        _view.Draw(pass.CreateCanvas(layout), _scene, _board, _bestScore, _spawnTime / SpawnDuration,
            layout.ToLogical(Input.MousePosition));
        _renderedFrames++;
    }

    protected override void OnUnload() => _content?.Dispose();

    private void StartGame()
    {
        _board.Reset();
        _spawnTime = 0;
        _scene = Scene.Playing;
    }
}
