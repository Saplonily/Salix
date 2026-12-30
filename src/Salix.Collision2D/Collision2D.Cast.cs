using System.Numerics;

namespace Salix.Collision;

public static partial class Collision2D
{
    public static bool Cast(Box2 moving, Vector2 displacement, Box2 target, out CastResult2D hit)
        => CastPair(moving, displacement, target, ContactRegion.Between(moving, target), out hit);

    public static bool Cast(Circle2 moving, Vector2 displacement, Box2 target, out CastResult2D hit)
        => CastPair(moving, displacement, target, ContactRegion.Between(moving, target), out hit);

    public static bool Cast(Box2 moving, Vector2 displacement, Circle2 target, out CastResult2D hit)
        => CastPair(moving, displacement, target, ContactRegion.Between(moving, target), out hit);

    public static bool Cast(Circle2 moving, Vector2 displacement, Circle2 target, out CastResult2D hit)
        => CastPair(moving, displacement, target, ContactRegion.Between(moving, target), out hit);

    public static bool Cast(Shape2 moving, Vector2 displacement, Shape2 target, out CastResult2D hit)
        => CastPair(moving, displacement, target, ContactRegion.Between(moving, target), out hit);

    private static bool CastPair(Shape2 moving, Vector2 displacement, Shape2 target, in ContactRegion region, out CastResult2D hit)
    {
        RequireFinite(displacement);
        hit = default;
        if (moving.IsEmpty || target.IsEmpty || displacement == default ||
            !region.Sweep(displacement, moving.Translated(displacement), target, out double time, out Vector2 normal))
        {
            return false;
        }

        var targets = new ShapeTargets(new ReadOnlySpan<Shape2>(in target), default);
        hit = new CastResult2D(time, normal, default, 0, 0);
        hit = WithSafePosition(new ReadOnlySpan<Shape2>(in moving), default, displacement, hit, targets);
        return true;
    }

    public static bool Cast(Shape2 moving, Vector2 position, Vector2 displacement,
        Shape2 target, out CastResult2D hit, Vector2 targetPosition = default)
        => Cast(new ReadOnlySpan<Shape2>(in moving), position, displacement,
            new ReadOnlySpan<Shape2>(in target), out hit, targetPosition);

    public static bool Cast(Shape2 moving, Vector2 position, Vector2 displacement,
        ReadOnlySpan<Shape2> targets, out CastResult2D hit, Vector2 targetPosition = default)
        => Cast(new ReadOnlySpan<Shape2>(in moving), position, displacement, targets, out hit, targetPosition);

    public static bool Cast(ReadOnlySpan<Shape2> moving, Vector2 position, Vector2 displacement,
        Shape2 target, out CastResult2D hit, Vector2 targetPosition = default)
        => Cast(moving, position, displacement, new ReadOnlySpan<Shape2>(in target), out hit, targetPosition);

    public static bool Cast(ReadOnlySpan<Shape2> moving, Vector2 position, Vector2 displacement,
        ReadOnlySpan<Shape2> targets, out CastResult2D hit, Vector2 targetPosition = default)
    {
        RequireFinite(position);
        RequireFinite(displacement);
        RequireFinite(targetPosition);
        hit = default;
        if (displacement == default || !FindEarlierHit(moving, position, displacement, targets, targetPosition, double.PositiveInfinity, out hit))
        {
            return false;
        }

        hit = WithSafePosition(moving, position, displacement, hit, new ShapeTargets(targets, targetPosition));
        return true;
    }

    internal static bool FindEarlierHit(ReadOnlySpan<Shape2> moving, Vector2 position, Vector2 displacement,
        ReadOnlySpan<Shape2> targets, Vector2 targetPosition, double bestTime, out CastResult2D hit)
    {
        hit = default;
        bool found = false;
        for (int i = 0; i < moving.Length; i++)
        {
            Shape2 a = moving[i].Translated(position);
            if (a.IsEmpty)
            {
                continue;
            }

            Shape2 end = moving[i].Translated(position + displacement);
            for (int j = 0; j < targets.Length; j++)
            {
                Shape2 b = targets[j].Translated(targetPosition);
                if (!b.IsEmpty && ContactRegion.Between(a, b).Sweep(displacement, end, b, out double time, out Vector2 normal)
                    && time < bestTime)
                {
                    bestTime = time;
                    hit = new CastResult2D(time, normal, default, i, j);
                    found = true;
                    if (time == 0)
                    {
                        return true;
                    }
                }
            }
        }

        return found;
    }

    internal static Vector2 At(Vector2 position, Vector2 displacement, double time)
        => new((float)(position.X + displacement.X * time), (float)(position.Y + displacement.Y * time));

    internal static CastResult2D WithSafePosition<T>(ReadOnlySpan<Shape2> moving, Vector2 start,
        Vector2 displacement, CastResult2D hit, T targets) where T : ICastTargets, allows ref struct
    {
        Vector2 end = At(start, displacement, hit.Time);
        if (end != start && targets.Blocks(moving, start, end))
        {
            // Rounding the origin, then adding the local offset, can put a surface inside
            // another shape. Most axis-aligned landings need just one ULP of the origin.
            Vector2 adjacent = new(Toward(end.X, start.X), Toward(end.Y, start.Y));
            if (!targets.Blocks(moving, start, adjacent))
            {
                return new CastResult2D(hit.Time, hit.Normal, adjacent, hit.MovingShapeIndex, hit.ShapeIndex);
            }

            double low = 0, high = hit.Time;
            Vector2 safe = start, blocked = end;
            while (true)
            {
                double mid = (low + high) * 0.5;
                Vector2 probe = At(start, displacement, mid);
                if (probe == safe || probe == blocked)
                {
                    break;
                }

                if (targets.Blocks(moving, start, probe))
                {
                    high = mid;
                    blocked = probe;
                }
                else
                {
                    low = mid;
                    safe = probe;
                }
            }

            end = safe;
        }

        return new CastResult2D(hit.Time, hit.Normal, end, hit.MovingShapeIndex, hit.ShapeIndex);

        static float Toward(float value, float start)
            => value > start ? MathF.BitDecrement(value) : value < start ? MathF.BitIncrement(value) : value;
    }

    internal static bool IntroducesOverlap(ReadOnlySpan<Shape2> moving, Vector2 start, Vector2 end,
        ReadOnlySpan<Shape2> targets, Vector2 targetPosition)
    {
        foreach (Shape2 shape in moving)
        {
            Shape2 after = shape.Translated(end);
            foreach (Shape2 target in targets)
            {
                Shape2 world = target.Translated(targetPosition);
                if (Overlaps(after, world) && !Overlaps(shape.Translated(start), world))
                {
                    return true;
                }
            }
        }

        return false;
    }

    internal interface ICastTargets
    {
        bool Blocks(ReadOnlySpan<Shape2> moving, Vector2 start, Vector2 end);
    }

    private readonly ref struct ShapeTargets : ICastTargets
    {
        private readonly ReadOnlySpan<Shape2> _shapes;
        private readonly Vector2 _position;

        internal ShapeTargets(ReadOnlySpan<Shape2> shapes, Vector2 position)
        {
            _shapes = shapes;
            _position = position;
        }

        public bool Blocks(ReadOnlySpan<Shape2> moving, Vector2 start, Vector2 end)
            => IntroducesOverlap(moving, start, end, _shapes, _position);
    }
}
