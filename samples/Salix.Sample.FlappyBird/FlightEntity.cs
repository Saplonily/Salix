using System.Numerics;
using Salix.EC;
using Salix.Rendering;
using static Salix.Sample.FlappyBird.FlightScene;

namespace Salix.Sample.FlappyBird;

internal abstract class FlightEntity : Entity2D
{
    protected static readonly Vector4 White = Vector4.One;
    protected FlightScene Flight => (FlightScene)Scene!;
    protected FlightArt Art => Flight.Art;

    protected static void DrawTiles(Canvas2D canvas, Sprite sprite, Vector2 position, Vector2 size, bool horizontal, float scroll = 0f)
    {
        Canvas2D clipped = canvas.Clipped(new(position.X, position.Y, size.X, size.Y));
        Vector2 axis = horizontal ? Vector2.UnitX : Vector2.UnitY;
        Vector2 tileSize = horizontal ? new(sprite.Width, size.Y) : new(size.X, sprite.Height);
        float tileLength = horizontal ? sprite.Width : sprite.Height;
        float length = horizontal ? size.X : size.Y;
        for (float tile = -Wrap(scroll, tileLength); tile < length; tile += tileLength)
        {
            clipped.Sprite(sprite, position + axis * tile, tileSize, White);
        }
    }

    protected static float Wrap(float value, float range)
    {
        float wrapped = value % range;
        return wrapped < 0f ? wrapped + range : wrapped;
    }
}
