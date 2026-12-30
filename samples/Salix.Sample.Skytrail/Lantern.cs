using System.Numerics;
using Salix.EC;
using Salix.Rendering;

namespace Salix.Sample.Skytrail;

internal sealed class Lantern : TrailPiece
{
    public Lantern(float x, float y) : base(x, y) { }

    public override void Draw(Canvas2D canvas)
        => Trail.Art.Lantern(canvas, Position, Trail.Time);
}
