using System.Numerics;
using Salix.EC;
using Salix.Rendering;

namespace Salix.Sample.Skytrail;

internal sealed partial class Trail : Scene
{
    public const int ViewWidth = 640;
    public const int ViewHeight = 360;
    private static readonly Vector2 Start = new(54, 1026);
    private static readonly Vector2 CameraLimit = new(WorldWidth - ViewWidth, WorldHeight - ViewHeight);
    private readonly Renderer2D _renderer;
    private readonly RenderTarget2D _world;
    private readonly RenderTarget2D _glow;
    private readonly RenderTarget2D _bloomPing;
    private readonly RenderTarget2D _bloomPong;
    private readonly GlowMaterial _glowMaterial;
    private readonly ulong _frameLimit;
    private readonly Flag _flag = new(1870, 150);
    private readonly MenuControls _menu = new();
    private readonly Runner _runner = new(Start);
    private readonly QueryView<Star> _stars;
    private readonly QueryView<Checkpoint> _checkpoints;
    private readonly QueryView<Lantern> _lanterns;
    private Vector2 _camera = new(0, WorldHeight - ViewHeight);
    private string _notice = "";
    private float _noticeUntil;
    private int _collected;
    private bool _paused;
    private bool _finished;

    public Artwork Art { get; }
    public TrailControls Controls { get; } = new();
    public float Time { get; private set; }
    public bool FlagReady => _collected == _stars.Count;
    public Checkpoint? Checkpoint { get; private set; }

    public Trail(Renderer2D renderer, Artwork art, RenderTarget2D world, RenderTarget2D glow,
        RenderTarget2D bloomPing, RenderTarget2D bloomPong, GlowMaterial glowMaterial)
    {
        _renderer = renderer;
        _world = world;
        _glow = glow;
        _bloomPing = bloomPing;
        _bloomPong = bloomPong;
        _glowMaterial = glowMaterial;
        _stars = GetEntities<Star>();
        _checkpoints = GetEntities<Checkpoint>();
        _lanterns = GetEntities<Lantern>();
        Art = art;
        ulong.TryParse(Environment.GetEnvironmentVariable("SALIX_SAMPLE_FRAMES"), out _frameLimit);
    }

    protected override void OnBegin()
    {
        Foothills();
        Crossing();
        Summit();
        _runner.Add(new GroundShadow(Art.Shadow));
        Add(_runner);
    }

    public void Save(Checkpoint checkpoint)
    {
        if (Checkpoint != checkpoint)
        {
            Checkpoint = checkpoint;
            Notify("SAVED");
        }
    }

    public void Notify(string message)
    {
        _notice = message;
        _noticeUntil = Time + 1.4f;
    }

    private void FollowRunner()
    {
        // Keep an ordinary jump inside the vertical dead zone.
        Vector2 feet = _runner.Position;
        _camera = Vector2.Clamp(_camera, feet - new Vector2(348, 224), feet - new Vector2(292, 146));
        _camera = Vector2.Clamp(_camera, Vector2.Zero, CameraLimit);
    }

    protected override void OnFixedUpdate(in UpdateContext context)
    {
        Controls.Update(context.Input);
        if (Controls.Pause.Pressed)
        {
            _paused = !_paused;
        }
        if (_paused || _finished)
        {
            return;
        }

        Time += context.DeltaTimeF;
        UpdateMembers(context);

        if (_runner.Bounds.Top > WorldHeight || Controls.Return.Pressed)
        {
            _runner.Respawn(Checkpoint?.Position ?? Start, Checkpoint?.Facing ?? 1);
            _camera = _runner.Position - new Vector2(ViewWidth / 2, 224);
        }
        FollowRunner();

        var bounds = _runner.Bounds;
        if (_runner.Grounded)
        {
            this.Overlap<FloorTrigger>(bounds).FirstOrDefault()?.Activate();
        }
        foreach (Star star in _stars)
        {
            if (star.TryCollect(bounds))
            {
                _collected++;
            }
        }

        _finished = FlagReady && this.Overlap<GoalArea>(bounds).Any();
    }

    protected override void OnUpdate(in UpdateContext context)
    {
        _menu.Update(context.Input);
        if (_menu.Exit.Pressed)
        {
            Game.Context.Exit();
        }
        else if (_menu.Restart.Pressed)
        {
            Game.ChangeScene(new Trail(_renderer, Art, _world, _glow, _bloomPing, _bloomPong, _glowMaterial));
        }
    }

    protected override void OnRender(in FrameTime time)
    {
        IPlatformWindow window = Game.Context.Window;
        var layout = ViewportLayout.Fit(ViewWidth, ViewHeight, window.ClientWidth, window.ClientHeight);
        using RenderFrame frame = _renderer.BeginFrame(window.ClientWidth, window.ClientHeight);
        float ascent = 1 - _camera.Y / CameraLimit.Y;
        using (RenderPass world = frame.BeginPass(_world, ClearColor.Transparent))
        {
            Canvas2D scene = world.CreateCanvas();
            Art.Sky(scene, Time, _camera, ascent);
            this.Draw2D(scene.Translated(-_camera));
        }

        using (RenderPass glow = frame.BeginPass(_glow, ClearColor.Transparent))
        {
            Canvas2D glowCanvas = glow.CreateCanvas().Translated(-_camera);
            Art.Glow(glowCanvas, _stars, _checkpoints, _lanterns, Time);
        }
        using (RenderPass horizontal = frame.BeginPass(_bloomPing, ClearColor.Transparent))
        {
            _glowMaterial.Blur(horizontal.CreateCanvas(), horizontal: true).Sprite(_glow.Color, Vector2.Zero);
        }
        using (RenderPass vertical = frame.BeginPass(_bloomPong, ClearColor.Transparent))
        {
            _glowMaterial.Blur(vertical.CreateCanvas(), horizontal: false).Sprite(_bloomPing.Color, Vector2.Zero);
        }

        using RenderPass pass = frame.BeginPass(frame.Output, new ClearColor(0.01f, 0.01f, 0.04f, 1));
        Canvas2D canvas = pass.CreateCanvas(layout);
        _glowMaterial.Bind(canvas, Time, _bloomPong.Color).Sprite(_world.Color, Vector2.Zero);
        Art.Map(canvas, _stars, _runner.Position, _flag.Position, FlagReady);
        string status = Time < _noticeUntil ? _notice : FlagReady ? "TO FLAG" : "GET STARS";
        Art.Hud(canvas, _collected, _stars.Count, status, _paused, _finished);
        if (_frameLimit > 0 && time.FrameCount + 1 >= _frameLimit)
        {
            Game.Context.Exit();
        }
    }
}
