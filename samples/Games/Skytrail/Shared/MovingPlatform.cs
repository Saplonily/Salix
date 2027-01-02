using System.Numerics;
using Salix.Collision;
using Salix.EC;
using Salix.Rendering;

namespace Salix.Sample.Skytrail;

internal sealed class MovingPlatform : Platform
{
    private readonly float _startX;
    private readonly float _travel;

    public MovingPlatform(float x, float y, float width, float height, Sprite sprite, float travel)
        : base(x, y, width, height, sprite, oneWay: true)
    {
        _startX = x;
        _travel = travel;
    }

    public override void Update(in UpdateContext context)
    {
        float x = _startX + _travel * (1 - MathF.Cos(Trail.Time * 1.6f)) * 0.5f;
        Surface.Shift = x - Position.X;
        Position = new Vector2(x, Position.Y);
    }

    public override void Draw(Canvas2D canvas)
    {
        canvas.Sprite(Trail.Art.Rail, new Vector2(_startX + Surface.LocalBounds.Center.X, Position.Y + 4));
        base.Draw(canvas);
    }
}

