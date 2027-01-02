using System.Numerics;
using Salix.Collision;
using Salix.EC;
using Salix.Rendering;

namespace Salix.Sample.Skytrail;

internal sealed class Star : TrailPiece
{
    private bool _collected;

    public Star(float x, float y) : base(x, y) { }

    public bool TryCollect(Box2 runner)
    {
        if (_collected || !Collision2D.Overlaps(runner, new Circle2(Position, 9)))
        {
            return false;
        }

        _collected = true;
        Visible = false;
        return true;
    }

    public override void Draw(Canvas2D canvas)
    {
        float bob = 2 * MathF.Sin(Trail.Time * 3 + Position.X);
        Trail.Art.Star(canvas, Position.X, Position.Y + bob);
    }
}

