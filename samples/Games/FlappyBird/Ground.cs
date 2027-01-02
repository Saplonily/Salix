using System.Numerics;
using Salix.EC;
using Salix.Rendering;
using static Salix.Sample.FlappyBird.FlightScene;

namespace Salix.Sample.FlappyBird;

internal sealed class Ground : FlightEntity
{
    private float _offset;

    public override void Update(in UpdateContext context)
    {
        if (Flight.State == GameState.Playing)
        {
            _offset += ScrollSpeed * context.DeltaTimeF;
        }
    }

    public override void Draw(Canvas2D canvas)
        => DrawTiles(canvas, Art.Ground, new Vector2(0f, GroundTop), new Vector2(DesignWidth, GroundHeight), horizontal: true, scroll: _offset);
}

