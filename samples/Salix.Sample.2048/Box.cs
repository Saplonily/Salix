using System.Numerics;

namespace Salix.Sample2048;

internal readonly record struct Box(float X, float Y, float Width, float Height)
{
    public Vector2 Position => new(X, Y);
    public Vector2 Size => new(Width, Height);
    public Vector2 Center => Position + Size * 0.5f;
    public float Bottom => Y + Height;

    public static Box Centered(float x, float y, float width, float height)
        => new(x - width / 2, y - height / 2, width, height);

    public bool Contains(Vector2 point)
        => point.X >= X && point.X < X + Width && point.Y >= Y && point.Y < Y + Height;

    public Box Inset(float amount) => new(X + amount, Y + amount, Width - 2 * amount, Height - 2 * amount);
}

