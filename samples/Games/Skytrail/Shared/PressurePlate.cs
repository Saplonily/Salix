using System.Numerics;
using Salix.Collision;
using Salix.EC;
using Salix.Rendering;

namespace Salix.Sample.Skytrail;

internal sealed class PressurePlate : TrailPiece
{
    private readonly Gate _gate;
    private readonly FloorTrigger _trigger;

    public PressurePlate(float x, float y, Gate gate) : base(x, y)
    {
        _gate = gate;
        _trigger = Add(new FloorTrigger(new Box2(-16, -4, 32, 4), Press));
    }

    private void Press()
    {
        _trigger.Collidable = false;
        _gate.Open();
        Trail.Notify("GATE OPEN");
    }

    public override void Draw(Canvas2D canvas)
        => canvas.Sprite(_trigger.Collidable ? Trail.Art.Plate : Trail.Art.PressedPlate, Position + new Vector2(-18, -18));
}

