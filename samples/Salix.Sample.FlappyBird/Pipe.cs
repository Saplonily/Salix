using System.Numerics;
using Salix.EC;
using Salix.Rendering;

namespace Salix.Sample.FlappyBird;

internal sealed class Pipe : FlightEntity
{
    public const float Width = 74f;
    public const float Gap = 172f;
    private const float CapHeight = 26f;
    private const float CapOverhang = 7f;
    private bool _scored;

    public override void Update(in UpdateContext context)
    {
        if (Flight.State != GameState.Playing)
        {
            return;
        }

        Position -= new Vector2(FlightScene.ScrollSpeed * context.DeltaTimeF, 0f);
        if (Position.X + Width + CapOverhang < -20f)
        {
            Flight.Remove(this);
        }
    }

    public bool TryScore(float birdX)
    {
        if (_scored || birdX <= Position.X + Width)
        {
            return false;
        }

        _scored = true;
        return true;
    }

    public override void Draw(Canvas2D canvas)
    {
        float gapBottom = Position.Y + Gap;
        Vector2 capSize = new(Width + CapOverhang * 2f, CapHeight);
        DrawTiles(canvas, Art.Pipe, new Vector2(Position.X, 0f), new Vector2(Width, Position.Y), horizontal: false);
        canvas.Sprite(Art.PipeCap, new Vector2(Position.X - CapOverhang, Position.Y - CapHeight), capSize, White);

        float bottomHeight = FlightScene.GroundTop - gapBottom;
        DrawTiles(canvas, Art.Pipe, new Vector2(Position.X, gapBottom), new Vector2(Width, bottomHeight), horizontal: false);
        canvas.Sprite(Art.PipeCap, new Vector2(Position.X - CapOverhang, gapBottom), capSize, White);
    }
}

