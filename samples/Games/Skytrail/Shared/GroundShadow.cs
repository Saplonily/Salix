using System.Numerics;
using Salix.Actions;
using Salix.Collision;
using Salix.EC;
using Salix.Rendering;

namespace Salix.Sample.Skytrail;

internal sealed class GroundShadow : Component, IDraw2D
{
    private readonly Sprite _sprite;
    public bool Visible => true;

    public GroundShadow(Sprite sprite) => _sprite = sprite;

    public void Draw(Canvas2D canvas)
    {
        Vector2 feet = ((Entity2D)Entity!).Position;
        if (Scene!.Raycast<SolidCollider>(feet, new Vector2(0, 180), out var hit))
        {
            Vector2 size = new(_sprite.Width * (1 - hit.Fraction * 0.5f), _sprite.Height);
            canvas.WithOpacity(1 - hit.Fraction).Sprite(_sprite, hit.Position - size * 0.5f, size, Color.White);
        }
    }
}

