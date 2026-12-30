using System.Numerics;
using Salix.Collision;
using Salix.EC;
using Salix.Rendering;

namespace Salix.Sample.Skytrail;

internal sealed class Checkpoint : TrailPiece
{
    public int Facing { get; }

    public Checkpoint(float x, float y, int facing) : base(x, y)
    {
        Facing = facing;
        Add(new FloorTrigger(new Box2(-24, -4, 48, 4), Activate));
    }

    private void Activate() => Trail.Save(this);

    public override void Draw(Canvas2D canvas)
    {
        Sprite sprite = Trail.Checkpoint == this ? Trail.Art.LitBeacon : Trail.Art.Beacon;
        canvas.Translated(Position).Scaled(new Vector2(Facing, 1)).Sprite(sprite, new Vector2(-18, -42));
    }
}

