using System.Numerics;
using Salix.Collision;
using Salix.EC;
using Salix.Rendering;

namespace Salix.Sample.Skytrail;

internal class Platform : TrailPiece
{
    private readonly Sprite _sprite;
    private readonly Vector2 _spriteOffset;
    protected SolidCollider Surface { get; }

    public Platform(float x, float y, float width, float height, Sprite sprite, float spriteTop = 0, bool oneWay = false)
        : base(x, y)
    {
        Surface = Add(new SolidCollider(new Box2(0, 0, width, height), oneWay));
        _sprite = sprite;
        _spriteOffset = new Vector2(0, spriteTop);
    }

    public override void Draw(Canvas2D canvas) => canvas.Sprite(_sprite, Position + _spriteOffset);
}

