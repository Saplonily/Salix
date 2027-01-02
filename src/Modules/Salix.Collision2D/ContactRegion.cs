using System.Numerics;

namespace Salix.Collision;

// The moving shape starts at the origin of displacement space. Axis-aligned cores
// (including points) only need their two opposite corners, not a polygon walk.
internal readonly partial struct ContactRegion
{
    private readonly Vertices _vertices;
    private readonly int _edgeCount;
    private readonly double _radius;
    private double Left => _vertices[0].X;
    private double Top => _vertices[0].Y;
    private double Right => _vertices[1].X;
    private double Bottom => _vertices[1].Y;

    private ContactRegion(Vector2 movingMin, Vector2 movingMax, Vector2 min, Vector2 max, double radius)
    {
        _vertices[0] = new Vector2D(min) - new Vector2D(movingMax);
        _vertices[1] = new Vector2D(max) - new Vector2D(movingMin);
        _radius = radius;
    }

    internal static ContactRegion Between(Vector2 origin, Box2 box) => new(origin, origin, box.Min, box.Max, 0);
    internal static ContactRegion Between(Vector2 origin, Circle2 circle) => new(origin, origin, circle.Center, circle.Center, circle.Radius);
    internal static ContactRegion Between(Box2 a, Box2 b) => new(a.Min, a.Max, b.Min, b.Max, 0);
    internal static ContactRegion Between(Circle2 a, Box2 b) => new(a.Center, a.Center, b.Min, b.Max, a.Radius);
    internal static ContactRegion Between(Box2 a, Circle2 b) => new(a.Min, a.Max, b.Center, b.Center, b.Radius);
    internal static ContactRegion Between(Circle2 a, Circle2 b)
        => new(a.Center, a.Center, b.Center, b.Center, (double)a.Radius + b.Radius);

    internal static ContactRegion Between(Shape2 a, Shape2 b) => (a.Kind, b.Kind) switch
    {
        (ShapeKind.Box, ShapeKind.Box) => Between(a.AsBox(), b.AsBox()),
        (ShapeKind.Box, ShapeKind.Circle) => Between(a.AsBox(), b.AsCircle()),
        (ShapeKind.Circle, ShapeKind.Box) => Between(a.AsCircle(), b.AsBox()),
        (ShapeKind.Circle, ShapeKind.Circle) => Between(a.AsCircle(), b.AsCircle()),
        _ => new ContactRegion(Core.From(a), Core.From(b))
    };

    internal static ContactRegion Between(Vector2 origin, Shape2 target) => target.Kind switch
    {
        ShapeKind.Box => Between(origin, target.AsBox()),
        ShapeKind.Circle => Between(origin, target.AsCircle()),
        _ => new ContactRegion(new Core(new Vector2D(origin)), Core.From(target))
    };

    internal static ContactRegion Between(Segment2 segment, Shape2 target) => new(Core.From(segment), Core.From(target));
    internal static ContactRegion Between(Segment2 a, Segment2 b) => new(Core.From(a), Core.From(b));

    internal bool ContainsOrigin(bool includeBoundary = false) => Penetration(default, out _, out _, includeBoundary);

    internal bool Penetration(Vector2 motion, out Penetration2D result, out bool deepening, bool includeBoundary = false)
    {
        if (_edgeCount != 0)
        {
            return PolygonPenetration(new Vector2D(motion), includeBoundary, out result, out deepening);
        }

        result = default;
        deepening = false;
        double x = -Math.Clamp(0, Left, Right);
        double y = -Math.Clamp(0, Top, Bottom);
        double squared = x * x + y * y;
        if (squared > 0)
        {
            if (includeBoundary ? squared > _radius * _radius : squared >= _radius * _radius)
            {
                return false;
            }

            double distance = Math.Sqrt(squared);
            result = new Penetration2D(new Vector2((float)(x / distance), (float)(y / distance)), _radius - distance);
            deepening = x * motion.X + y * motion.Y < 0;
            return true;
        }

        // Of equally short exits prefer the one most aligned with motion. This also lets
        // coincident centers separate in any direction instead of picking an arbitrary wall.
        double depth = -Left;
        Vector2 normal = -Vector2.UnitX;
        Consider(Right, Vector2.UnitX);
        Consider(-Top, -Vector2.UnitY);
        Consider(Bottom, Vector2.UnitY);
        if (!includeBoundary && depth + _radius <= 0)
        {
            return false;
        }

        result = new Penetration2D(normal, depth + _radius);
        deepening = Vector2.Dot(normal, motion) < 0;
        return true;

        void Consider(double candidate, Vector2 direction)
        {
            if (candidate < depth || candidate == depth && Vector2.Dot(direction, motion) > Vector2.Dot(normal, motion))
            {
                depth = candidate;
                normal = direction;
            }
        }
    }
}
