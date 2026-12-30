namespace Salix.Collision;

internal readonly partial struct ContactRegion
{
    // Every supported core is a center plus zero, one or two symmetric segments.
    // Reflection only negates the center; Minkowski addition concatenates the segments.
    private readonly struct Core
    {
        internal readonly Vector2D Center, U, V;
        internal readonly double Radius;

        internal Core(Vector2D center, Vector2D u = default, Vector2D v = default, double radius = 0)
        {
            Center = center;
            U = u;
            V = v;
            Radius = radius;
        }

        internal static Core From(Shape2 shape) => shape.Kind switch
        {
            ShapeKind.Box => From(shape.AsBox(), 0),
            ShapeKind.Circle => new Core(new Vector2D(shape.AsCircle().Center), radius: shape.AsCircle().Radius),
            ShapeKind.Capsule => From(shape.AsCapsule().Segment, shape.AsCapsule().Radius),
            ShapeKind.OrientedBox => From(shape.AsOrientedBox()),
            ShapeKind.RoundedBox => From(shape.AsRoundedBox().Bounds, shape.AsRoundedBox().Radius),
            _ => throw new System.Diagnostics.UnreachableException()
        };

        internal static Core From(Segment2 segment, double radius = 0)
        {
            Vector2D a = new(segment.Start), b = new(segment.End);
            return new Core((a + b) * 0.5, (b - a) * 0.5, radius: radius);
        }

        private static Core From(Box2 box, double radius)
        {
            Vector2D min = new(box.Min), max = new(box.Max);
            Vector2D half = (max - min) * 0.5;
            // Subtracting the stored edges in double can give a smaller extent than the public float size.
            radius = Math.Min(radius, Math.Min(half.X, half.Y));
            return new Core((min + max) * 0.5, new Vector2D(half.X - radius, 0), new Vector2D(0, half.Y - radius), radius);
        }

        private static Core From(OrientedBox2 box)
        {
            Vector2D axis = box.Axis;
            return new Core(new Vector2D(box.Center), axis * (0.5 * box.Size.X), axis.Perpendicular * (0.5 * box.Size.Y));
        }
    }
}
