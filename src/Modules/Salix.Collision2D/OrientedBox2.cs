using System.Numerics;

namespace Salix.Collision;

/// <summary>A box rotated about its center, in radians. Positive angles turn clockwise in Y-down coordinates.</summary>
public readonly struct OrientedBox2
{
    public Vector2 Center { get; }
    public Vector2 Size { get; }
    public float Rotation { get; }
    public bool IsEmpty => Size.X == 0 || Size.Y == 0;
    public Box2 Bounds => GetBounds(Center, Size, Axis);

    internal Vector2D Axis
    {
        get
        {
            // An exact quarter turn in the public float angle must keep an axis-aligned edge parallel.
            (double sin, double cos) = Rotation % (MathF.PI / 2) == 0
                ? double.SinCosPi(Rotation / (double)MathF.PI)
                : Math.SinCos(Rotation);
            return new Vector2D(cos, sin);
        }
    }

    public OrientedBox2(Vector2 center, Vector2 size, float rotation)
    {
        Collision2D.RequireFinite(center);
        Box2.RequireSize(size, nameof(size));
        if (!float.IsFinite(rotation))
        {
            throw new ArgumentOutOfRangeException(nameof(rotation), SR.NonFinite);
        }

        Center = center;
        Size = size;
        Rotation = rotation;
        _ = Bounds;
    }

    public OrientedBox2 Translated(Vector2 offset) => new(Center + offset, Size, Rotation);

    public bool Contains(Vector2 point)
    {
        Collision2D.RequireFinite(point);
        Vector2D delta = new Vector2D(point) - new Vector2D(Center), axis = Axis;
        double x = delta.Dot(axis), y = axis.Cross(delta);
        return x >= -0.5 * Size.X && x < 0.5 * Size.X && y >= -0.5 * Size.Y && y < 0.5 * Size.Y;
    }

    private static Box2 GetBounds(Vector2 center, Vector2 size, Vector2D axis)
    {
        double cos = Math.Abs(axis.X), sin = Math.Abs(axis.Y);
        Vector2D extent = new((size.X * cos + size.Y * sin) * 0.5, (size.X * sin + size.Y * cos) * 0.5);
        Vector2D origin = new(center);
        return Box2.FromMinMax((origin - extent).ToVector2(), (origin + extent).ToVector2());
    }
}
