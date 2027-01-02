using System.Numerics;

namespace Salix.Collision;

public readonly struct Circle2
{
    public Vector2 Center { get; }
    public float Radius { get; }
    public bool IsEmpty => Radius == 0;
    public Box2 Bounds => Box2.FromMinMax(Center - new Vector2(Radius), Center + new Vector2(Radius));

    public Circle2(Vector2 center, float radius)
    {
        Collision2D.RequireFinite(center);
        if (!float.IsFinite(radius * 2))
        {
            throw new ArgumentOutOfRangeException(nameof(radius), SR.NonFinite);
        }

        ArgumentOutOfRangeException.ThrowIfNegative(radius);
        Collision2D.RequireFinite(Vector2.Abs(center) + new Vector2(radius), nameof(radius));
        Center = center;
        Radius = radius;
    }

    public Circle2 Translated(Vector2 offset) => new(Center + offset, Radius);

    public bool Contains(Vector2 point)
    {
        Collision2D.RequireFinite(point);
        return Collision2D.WithinRadius(point, Center, Radius);
    }
}
