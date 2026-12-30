using System.Numerics;

namespace Salix.Collision;

/// <summary>A segment expanded by a disk. A zero radius makes the capsule empty.</summary>
public readonly struct Capsule2
{
    public Segment2 Segment { get; }
    public float Radius { get; }
    public bool IsEmpty => Radius == 0;
    public Box2 Bounds => Segment.Bounds.Inflated(Radius);

    public Capsule2(Vector2 start, Vector2 end, float radius) : this(new Segment2(start, end), radius) { }

    public Capsule2(Segment2 segment, float radius)
    {
        Collision2D.RequireRadius(radius);
        Segment = segment;
        Radius = radius;
        _ = Bounds;
    }

    public Capsule2 Translated(Vector2 offset) => new(Segment.Translated(offset), Radius);

    public bool Contains(Vector2 point)
    {
        Collision2D.RequireFinite(point);
        return !IsEmpty && ContactRegion.Between(point, this).ContainsOrigin();
    }
}
