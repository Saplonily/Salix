using Salix.IO;
using Salix.Rendering;
using Salix.Resource;

namespace Salix.Sample2048;

public sealed class PuzzleGame : Game
{
    private readonly IBlobSource<string> _assets;
    private readonly Board _board = new(new Random());
    private readonly PuzzleControls _controls = new();
    private PuzzleLayout _layout;
    private Renderer2D _renderer = null!;
    private ContentManager<string> _content = null!;
    private GameView _view = null!;
    private Scene _scene = Scene.Title;
    private Scene _beforeConfirmation;
    private System.Drawing.Rectangle _safeArea;
    private long _bestScore;
    private ulong _frameLimit;
    private ulong _renderedFrames;

    public static (int Width, int Height) DefaultWindowSize =>
        ((int)(PuzzleLayout.Width * PuzzleLayout.DefaultScale), (int)(PuzzleLayout.MinimumHeight * PuzzleLayout.DefaultScale));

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
        if (_safeArea != Window.SafeArea)
        {
            _controls.CancelPointer();
            _safeArea = Window.SafeArea;
        }
        if (_safeArea.Width <= 0 || _safeArea.Height <= 0) return;
        _layout = new PuzzleLayout(Window.ClientWidth, Window.ClientHeight, _safeArea);
        InputContext input = FrameInput.Transformed(_layout.Viewport.InverseTransform);
        Box button = _layout.ActionBounds(_scene);
        _controls.Update(input, button, _scene == Scene.Playing ? _layout.Board : null);
        if (_controls.Exit.Pressed || (_frameLimit > 0 && _renderedFrames >= _frameLimit))
        {
            Exit();
            return;
        }

        _view.Update((float)frameTime.DeltaSeconds, _controls.ButtonHeld, _controls.ButtonHovered);
        if (_controls.Activated)
        {
            _view.Activate(button);
            if (_scene == Scene.ConfirmTitle)
            {
                Show(Scene.Title);
            }
            else if (_scene == Scene.Won)
            {
                Show(_board.CanMove ? Scene.Playing : Scene.GameOver);
            }
            else
            {
                _board.Reset();
                Show(Scene.Playing);
            }
            return;
        }
        if (_scene != Scene.Playing) return;

        if (_controls.Direction is MoveDirection move)
        {
            bool alreadyWon = _board.HasWon;
            if (_board.Move(move))
            {
                _bestScore = Math.Max(_bestScore, _board.Score);
                _view.StartMove();
                if (!alreadyWon && _board.HasWon)
                    Show(Scene.Won);
                else if (!_board.CanMove)
                    Show(Scene.GameOver);
            }
        }
    }

    protected override void OnRender(in FrameTime frameTime)
    {
        int width = Window.ClientWidth;
        int height = Window.ClientHeight;
        if (_safeArea.Width <= 0 || _safeArea.Height <= 0)
        {
            return;
        }

        using RenderFrame frame = _renderer.BeginFrame(width, height);
        using RenderPass pass = frame.BeginPass(frame.Output, new ClearColor(0, 0, 0, 1));
        _view.Draw(pass.CreateCanvas().Transformed(_layout.Viewport.Transform), _layout, _scene, _board, _bestScore);
        _renderedFrames++;
    }

    protected override void OnResize(int width, int height) => _controls.CancelPointer();

    protected override void OnSuspend() => _controls.CancelPointer();

    protected override void OnUnload() => _content?.Dispose();

    private void OnBack()
    {
        if (_scene == Scene.ConfirmTitle)
        {
            Show(_beforeConfirmation);
            return;
        }
        _beforeConfirmation = _scene;
        Show(Scene.ConfirmTitle);
    }

    private void Show(Scene scene)
    {
        IBackNavigation? back = Window.GetFeature<IBackNavigation>();
        if (back is not null) back.Handler = scene == Scene.Title ? null : OnBack;
        _controls.CancelPointer();
        _view.Enter(_scene, scene);
        _scene = scene;
    }
}
