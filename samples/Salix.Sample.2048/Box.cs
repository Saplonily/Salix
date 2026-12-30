using System.Globalization;
using System.Numerics;
using Salix.Rendering;
using Salix.Resource;

namespace Salix.Sample2048;

internal readonly record struct Box(float X, float Y, float Width, float Height)
{
    public Vector2 Position => new(X, Y);
    public Vector2 Size => new(Width, Height);

    public bool Contains(Vector2 point)
        => point.X >= X && point.X < X + Width && point.Y >= Y && point.Y < Y + Height;

    public Box Inset(float amount) => new(X + amount, Y + amount, Width - 2 * amount, Height - 2 * amount);
}

