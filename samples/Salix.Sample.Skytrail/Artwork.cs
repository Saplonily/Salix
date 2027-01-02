using System.Drawing;
using System.Numerics;
using Salix.EC;
using Salix.Rendering;

namespace Salix.Sample.Skytrail;

internal sealed partial class Artwork
{
    private static readonly Color SummitSky = Color.FromSrgb(0xACAAFFFF);
    private static readonly Color SideRidge = Color.FromSrgb(0x30264DFF);
    private static readonly Color SideFoothill = Color.FromSrgb(0x242040FF);
    private static readonly Color StarGlowTint = new(3.0f, 2.2f, 0.55f, 1);
    private static readonly Color BeaconGlowTint = new(1.8f, 2.4f, 3.0f, 1);
    private readonly Sprite _sky;
    private readonly Sprite _sun;
    private readonly Sprite _twinkle;
    private readonly Sprite _cloud;
    private readonly Sprite _ridges;
    private readonly Sprite _star;
    private readonly Sprite[] _flagFrames;
    private readonly Sprite[] _readyFlagFrames;
    private readonly Sprite[] _runnerFrames;

    public Sprite Shadow { get; }
    public Sprite StartLedge { get; }
    public Sprite LowBridge { get; }
    public Sprite LowerLedge { get; }
    public Sprite Lift { get; }
    public Sprite Rail { get; }
    public Sprite UpperLedge { get; }
    public Sprite HighBridge { get; }
    public Sprite SummitLedge { get; }
    public Sprite Spring { get; }
    public Sprite Crumble { get; }
    public Sprite Gate { get; }
    public Sprite Plate { get; }
    public Sprite PressedPlate { get; }
    public Sprite Beacon { get; }
    public Sprite LitBeacon { get; }

    public Artwork(SpriteSet sprites, BitmapFont font)
    {
        _sky = sprites["sky"];
        _sun = sprites["sun"];
        _twinkle = sprites["twinkle"];
        _cloud = sprites["cloud"];
        _ridges = sprites["ridges"];
        _star = sprites["star"];
        _flagFrames = ReadFrames(sprites, "flag", 8);
        _readyFlagFrames = ReadFrames(sprites, "flag-ready", 8);
        _runnerFrames = ReadFrames(sprites, "runner", 5);
        Shadow = sprites["shadow"];
        StartLedge = sprites["start"];
        LowBridge = sprites["low-bridge"];
        LowerLedge = sprites["lower"];
        Lift = sprites["lift"];
        Rail = sprites["rail"];
        UpperLedge = sprites["upper"];
        HighBridge = sprites["high-bridge"];
        SummitLedge = sprites["summit"];
        Spring = sprites["spring"];
        Crumble = sprites["crumble"];
        Gate = sprites["gate"];
        Plate = sprites["plate"];
        PressedPlate = sprites["plate-on"];
        Beacon = sprites["beacon"];
        LitBeacon = sprites["beacon-on"];

        _font = font;
        _mapPanel = sprites["hud-map"];
        _mapRunner = sprites["hud-runner"];
        _scorePanel = sprites["hud-score"];
        _footer = sprites["hud-footer"];
        _keycap = sprites["hud-keycap"];
        _scoreStar = sprites["hud-star"];
        _shade = sprites["hud-shade"];
        _pausedPanel = sprites["hud-paused"];
        _clearPanel = sprites["hud-clear"];
    }

    private static Sprite[] ReadFrames(SpriteSet sprites, string name, int count)
        => Enumerable.Range(0, count).Select(i => sprites[$"{name}/{i}"]).ToArray();

    public void SideScenery(Canvas2D canvas, Rectangle safeArea, Rectangle viewport)
    {
        DrawSideScenery(canvas, Rectangle.FromLTRB(safeArea.Left, viewport.Top, viewport.Left, viewport.Bottom), mirror: false);
        DrawSideScenery(canvas, Rectangle.FromLTRB(viewport.Right, viewport.Top, safeArea.Right, viewport.Bottom), mirror: true);
    }

    private void DrawSideScenery(Canvas2D canvas, Rectangle bounds, bool mirror)
    {
        if (bounds.Width < bounds.Height / 12f) return;

        canvas = canvas.Clipped(bounds);
        Vector2 Point(float x, float y) => new(bounds.Left + (mirror ? 1 - x : x) * bounds.Width, bounds.Top + y * bounds.Height);

        canvas.Quad(Point(0, 0.81f), Point(0.32f, 0.58f), Point(0.94f, 1), Point(0, 1), SideRidge);
        canvas.Quad(Point(0.08f, 1), Point(0.64f, 0.72f), Point(1, 0.87f), Point(1, 1), SideFoothill);

        float scale = bounds.Height / (float)Trail.ViewHeight;
        Twinkle(0.32f, 0.21f, 4);
        Twinkle(0.68f, 0.30f, 8);
        Twinkle(0.45f, 0.46f, 5);
        Twinkle(0.78f, 0.56f, 3);
        Twinkle(0.19f, 0.51f, 3);

        void Twinkle(float x, float y, float size)
        {
            Vector2 extent = new(size * scale);
            canvas.Sprite(_twinkle, Point(x, y) - extent * 0.5f, extent, Lilac);
        }
    }

    public void Sky(Canvas2D canvas, float time, Vector2 camera, float ascent)
    {
        canvas.Sprite(_sky, Vector2.Zero, _sky.Size, Color.Lerp(Color.White, SummitSky, ascent));
        for (int i = 0; i < 62; i++)
        {
            int x = (i * 239) % Trail.ViewWidth;
            int y = (i * i * 7 + 13) % 129;
            int size = i % 7 == 0 ? 2 : 1;
            canvas.WithOpacity(0.55f + 0.35f * MathF.Sin(i + time * 2))
                .Sprite(_twinkle, new Vector2(x, y), new Vector2(size), Color.White);
        }

        canvas.Sprite(_sun, new Vector2(133 - camera.X * 0.04f, 145 + ascent * 66) - _sun.Size * 0.5f);
        for (int i = 0; i < 8; i++)
        {
            float x = (i * 221 + time * (4 + i % 3) + 780 - camera.X * 0.12f) % 780 - 120;
            canvas.Sprite(_cloud, new Vector2(x, 48 + i * 71 % 165 + ascent * 48));
        }

        Vector2 ridge = new(-camera.X * 0.25f, Trail.ViewHeight - _ridges.Height + ascent * 80);
        canvas.Sprite(_ridges, ridge);
        canvas.Sprite(_ridges, ridge + new Vector2(2 * _ridges.Width, 0), new Vector2(-_ridges.Width, _ridges.Height), Color.White);
    }

    public void Glow(Canvas2D canvas, QueryView<Star> stars, QueryView<Checkpoint> checkpoints,
        QueryView<Lantern> lanterns, float time)
    {
        foreach (Star star in stars)
        {
            if (!star.Visible)
            {
                continue;
            }

            float bob = 2 * MathF.Sin(time * 3 + star.Position.X);
            canvas.Sprite(_star, star.Position + new Vector2(-_star.Width, -_star.Height) * 0.5f + new Vector2(0, bob),
                _star.Size, StarGlowTint);
        }

        foreach (Checkpoint checkpoint in checkpoints)
        {
            canvas.Translated(checkpoint.Position).Scaled(new Vector2(checkpoint.Facing, 1))
                .Sprite(LitBeacon, new Vector2(-18, -42), LitBeacon.Size, BeaconGlowTint);
        }

        foreach (Lantern lantern in lanterns)
        {
            float pulse = 0.9f + 0.1f * MathF.Sin(time * 4 + lantern.Position.X * 0.02f);
            canvas.Sprite(LitBeacon, lantern.Position + new Vector2(-18, -42), LitBeacon.Size,
                BeaconGlowTint * pulse);
        }
    }

    public void Lantern(Canvas2D canvas, Vector2 position, float time)
    {
        float pulse = 0.86f + 0.14f * MathF.Sin(time * 4 + position.X * 0.02f);
        canvas.Sprite(LitBeacon, position + new Vector2(-18, -42), LitBeacon.Size, new Color(1, 1, 1, pulse));
    }

    public void Star(Canvas2D canvas, float x, float y)
        => canvas.Sprite(_star, new Vector2(x, y) - _star.Size * 0.5f);

    public void Flag(Canvas2D canvas, float time, bool ready)
    {
        Sprite[] frames = ready ? _readyFlagFrames : _flagFrames;
        int frame = (int)(time * 5 / MathF.Tau * frames.Length) % frames.Length;
        Sprite flag = frames[frame];
        canvas.Sprite(flag, new Vector2(-3, -flag.Height));
        if (ready)
        {
            Star(canvas, 0, -flag.Height);
        }
    }

    public void Runner(Canvas2D canvas, int stride)
    {
        Sprite frame = _runnerFrames[stride + 2];
        canvas.Sprite(frame, new Vector2(-16, -frame.Height));
    }
}
