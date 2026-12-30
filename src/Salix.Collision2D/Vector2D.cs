using System.Numerics;

namespace Salix.Collision;

// Keep coordinate differences, projections and contact times in double until the public result.
internal readonly struct Vector2D
{
    internal readonly double X;
    internal readonly double Y;

    internal Vector2D(double x, double y)
    {
        X = x;
        Y = y;
    }

    internal Vector2D(Vector2 value) : this(value.X, value.Y) { }

    internal double LengthSquared => Dot(this);
    internal double Length => Math.Sqrt(LengthSquared);
    internal Vector2 Unit => (this * (1 / Length)).ToVector2();
    internal Vector2D Perpendicular => new(-Y, X);
    internal double Dot(Vector2D other) => X * other.X + Y * other.Y;
    internal double Cross(Vector2D other) => X * other.Y - Y * other.X;
    internal Vector2 ToVector2() => new((float)X, (float)Y);

    public static Vector2D operator +(Vector2D a, Vector2D b) => new(a.X + b.X, a.Y + b.Y);
    public static Vector2D operator -(Vector2D a, Vector2D b) => new(a.X - b.X, a.Y - b.Y);
    public static Vector2D operator -(Vector2D v) => new(-v.X, -v.Y);
    public static Vector2D operator *(Vector2D v, double scalar) => new(v.X * scalar, v.Y * scalar);
}
