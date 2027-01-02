using Salix.Collision;
using Salix.EC;

namespace Salix.Sample.Skytrail;

internal sealed class SolidCollider : Collider2D
{
    public bool OneWay { get; }
    public float Top => ((Entity2D)Entity!).Position.Y + LocalBounds.Top;
    public float Shift { get; set; }

    public SolidCollider(Box2 box, bool oneWay) : base(box)
    {
        OneWay = oneWay;
    }
}
