using System.Numerics;
using Salix.Collision;
using Salix.EC;
using Salix.Rendering;

namespace Salix.Sample.Skytrail;

internal sealed class Gate : TrailPiece
{
    private readonly SolidCollider _barrier;

    public Gate(float x, float y) : base(x, y)
    {
        _barrier = Add(new SolidCollider(new Box2(-12, -112, 24, 112), oneWay: false));
    }

    public void Open()
    {
        _barrier.Collidable = false;
        Visible = false;
    }

    public override void Draw(Canvas2D canvas) => canvas.Sprite(Trail.Art.Gate, Position + new Vector2(-12, -112));
}

