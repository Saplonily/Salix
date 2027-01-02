using System.Numerics;
using System.Runtime.CompilerServices;

namespace Salix.Collision;

/// <summary>Stateless tests in a shared coordinate space. Overlap requires positive area.</summary>
public static partial class Collision2D
{
    public static bool Overlaps(Box2 a, Box2 b) => !a.IsEmpty && !b.IsEmpty &&
        a.Left < b.Right && b.Left < a.Right && a.Top < b.Bottom && b.Top < a.Bottom;

    public static bool Overlaps(Circle2 a, Circle2 b) => !a.IsEmpty && !b.IsEmpty &&
        WithinRadius(a.Center, b.Center, (double)a.Radius + b.Radius);

    public static bool Overlaps(Box2 box, Circle2 circle) => !box.IsEmpty &&
        WithinRadius(Vector2.Clamp(circle.Center, box.Min, box.Max), circle.Center, circle.Radius);

    public static bool Overlaps(Circle2 circle, Box2 box) => Overlaps(box, circle);

    public static bool Overlaps(Shape2 a, Shape2 b) => (a.Kind, b.Kind) switch
    {
        (ShapeKind.Box, ShapeKind.Box) => Overlaps(a.AsBox(), b.AsBox()),
        (ShapeKind.Box, ShapeKind.Circle) => Overlaps(a.AsBox(), b.AsCircle()),
        (ShapeKind.Circle, ShapeKind.Box) => Overlaps(a.AsCircle(), b.AsBox()),
        (ShapeKind.Circle, ShapeKind.Circle) => Overlaps(a.AsCircle(), b.AsCircle()),
        _ => !a.IsEmpty && !b.IsEmpty && ContactRegion.Between(a, b).ContainsOrigin()
    };

    /// <summary>Includes touching endpoints and collinear overlap.</summary>
    public static bool Intersects(Segment2 a, Segment2 b) => ContactRegion.Between(a, b).ContainsOrigin(includeBoundary: true);

    /// <summary>Tests a closed segment against the interior and boundary of a nonempty shape.</summary>
    public static bool Intersects(Segment2 segment, Shape2 shape)
        => !shape.IsEmpty && ContactRegion.Between(segment, shape).ContainsOrigin(includeBoundary: true);

    public static bool Intersects(Shape2 shape, Segment2 segment) => Intersects(segment, shape);

    public static bool Overlaps(Shape2 a, ReadOnlySpan<Shape2> b) => Overlaps(new ReadOnlySpan<Shape2>(in a), b);
    public static bool Overlaps(ReadOnlySpan<Shape2> a, Shape2 b) => Overlaps(b, a);

    public static bool Overlaps(ReadOnlySpan<Shape2> a, ReadOnlySpan<Shape2> b)
        => Overlaps(a, default, b, default);

    public static bool Overlaps(ReadOnlySpan<Shape2> a, Vector2 positionA, ReadOnlySpan<Shape2> b, Vector2 positionB)
    {
        RequireFinite(positionA);
        RequireFinite(positionB);
        foreach (Shape2 local in a)
        {
            Shape2 world = positionA == default ? local : local.Translated(positionA);
            foreach (Shape2 other in b)
            {
                if (Overlaps(world, positionB == default ? other : other.Translated(positionB)))
                {
                    return true;
                }
            }
        }

        return false;
    }

    internal static bool WithinRadius(Vector2 a, Vector2 b, double radius)
    {
        double x = (double)a.X - b.X;
        double y = (double)a.Y - b.Y;
        return x * x + y * y < radius * radius;
    }

    internal static void RequireRadius(float radius)
    {
        if (!float.IsFinite(radius))
        {
            throw new ArgumentOutOfRangeException(nameof(radius), SR.NonFinite);
        }

        ArgumentOutOfRangeException.ThrowIfNegative(radius);
    }

    internal static void RequireFinite(Vector2 value, [CallerArgumentExpression(nameof(value))] string? name = null)
    {
        if (!float.IsFinite(value.X) || !float.IsFinite(value.Y))
        {
            throw new ArgumentOutOfRangeException(name, SR.NonFinite);
        }
    }
}
