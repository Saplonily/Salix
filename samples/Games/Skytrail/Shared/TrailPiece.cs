using System.Numerics;
using Salix.Collision;
using Salix.EC;
using Salix.Rendering;

namespace Salix.Sample.Skytrail;

internal abstract class TrailPiece : Entity2D
{
    protected TrailPiece(float x, float y) => Position = new Vector2(x, y);

    protected Trail Trail => (Trail)Scene!;
}
