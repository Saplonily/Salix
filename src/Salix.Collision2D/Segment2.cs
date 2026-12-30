using System.Numerics;

namespace Salix.Collision;

/// <summary>A closed line segment. Coincident endpoints represent one point.</summary>
public readonly struct Segment2
{
    public Vector2 Start { get; }
    public Vector2 End { get; }
    public Box2 Bounds => Box2.FromMinMax(Vector2.Min(Start, End), Vector2.Max(Start, End));
    public float Length => (float)Delta.Length;
    public Vector2 Direction => Start == End ? Vector2.Zero : Delta.Unit;
    private Vector2D Delta => new Vector2D(End) - new Vector2D(Start);

    public Segment2(Vector2 start, Vector2 end)
    {
        Collision2D.RequireFinite(start);
        Collision2D.RequireFinite(end);
        Collision2D.RequireFinite(end - start, nameof(end));
        Start = start;
        End = end;
    }

    public Segment2 Translated(Vector2 offset) => new(Start + offset, End + offset);

    public Vector2 ClosestPoint(Vector2 point) => Project(point).ToVector2();

    public float DistanceTo(Vector2 point) => (float)(Project(point) - new Vector2D(point)).Length;

    private Vector2D Project(Vector2 point)
    {
        Collision2D.RequireFinite(point);
        Vector2D start = new(Start), delta = Delta;
        double projection = (new Vector2D(point) - start).Dot(delta);
        if (projection <= 0)
        {
            return start;
        }

        return projection >= delta.LengthSquared ? new Vector2D(End) : start + delta * (projection / delta.LengthSquared);
    }
}
