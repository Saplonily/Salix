using System.Numerics;
using Salix.Collision;
using Salix.EC;
using Salix.Rendering;

namespace Salix.Sample.Skytrail;

internal sealed class Flag : TrailPiece
{
    public Flag(float x, float y) : base(x, y)
    {
        Add(new GoalArea(new Box2(-4, -40, 8, 40), new Box2(0, -35, 24, 15)));
    }

    public override void Draw(Canvas2D canvas)
        => Trail.Art.Flag(canvas.Translated(Position), Trail.Time, Trail.FlagReady);
}

