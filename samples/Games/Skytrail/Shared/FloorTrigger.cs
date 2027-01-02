using Salix.Collision;
using Salix.EC;

namespace Salix.Sample.Skytrail;

internal sealed class FloorTrigger : Collider2D
{
    public Action Activate { get; }

    public FloorTrigger(Shape2 region, Action activate) : base(region)
    {
        Activate = activate;
    }
}

