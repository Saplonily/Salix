using System.Numerics;
using Salix.Collision;

namespace Salix.EC;

public static class SceneCollision
{
    private static CollisionCandidates<T, Predicate<T>?> Candidates<T>(Scene scene, Predicate<T>? filter)
        where T : Collider2D
        => new(scene, filter, filter is null ? null : static (item, predicate) => predicate!(item));

    private static CollisionCandidates<T, TState> Candidates<T, TState>(Scene scene, TState state, Func<T, TState, bool> filter)
        where T : Collider2D
    {
        ArgumentNullException.ThrowIfNull(filter);
        return new(scene, state, filter);
    }

    public static OverlapQuery<T> Overlap<T>(this Scene scene, Shape2 shape,
        Vector2 position = default, Predicate<T>? filter = null) where T : Collider2D
        => new(new(Candidates(scene, filter), shape, default, position));

    public static OverlapQuery<T> Overlap<T>(this Scene scene, ReadOnlySpan<Shape2> shapes,
        Vector2 position = default, Predicate<T>? filter = null) where T : Collider2D
        => new(new(Candidates(scene, filter), default, shapes, position));

    public static OverlapQuery<T, TState> Overlap<T, TState>(this Scene scene, Shape2 shape,
        TState state, Func<T, TState, bool> filter, Vector2 position = default) where T : Collider2D
        => new(Candidates(scene, state, filter), shape, default, position);

    public static OverlapQuery<T, TState> Overlap<T, TState>(this Scene scene, ReadOnlySpan<Shape2> shapes,
        TState state, Func<T, TState, bool> filter, Vector2 position = default) where T : Collider2D
        => new(Candidates(scene, state, filter), default, shapes, position);

    public static bool Cast<T>(this Scene scene, Shape2 shape, Vector2 displacement,
        out CastHit2D<T> hit, Predicate<T>? filter = null) where T : Collider2D
        => scene.Cast(shape, default, displacement, out hit, filter);

    public static bool Cast<T>(this Scene scene, ReadOnlySpan<Shape2> shapes, Vector2 displacement,
        out CastHit2D<T> hit, Predicate<T>? filter = null) where T : Collider2D
        => scene.Cast(shapes, default, displacement, out hit, filter);

    public static bool Cast<T>(this Scene scene, Shape2 shape, Vector2 position, Vector2 displacement,
        out CastHit2D<T> hit, Predicate<T>? filter = null) where T : Collider2D
        => Cast(Candidates(scene, filter), new ReadOnlySpan<Shape2>(in shape), position, displacement, out hit);

    public static bool Cast<T>(this Scene scene, ReadOnlySpan<Shape2> shapes, Vector2 position, Vector2 displacement,
        out CastHit2D<T> hit, Predicate<T>? filter = null) where T : Collider2D
        => Cast(Candidates(scene, filter), shapes, position, displacement, out hit);

    public static bool Cast<T, TState>(this Scene scene, Shape2 shape, Vector2 position, Vector2 displacement,
        out CastHit2D<T> hit, TState state, Func<T, TState, bool> filter) where T : Collider2D
        => Cast(Candidates(scene, state, filter), new ReadOnlySpan<Shape2>(in shape), position, displacement, out hit);

    public static bool Cast<T, TState>(this Scene scene, ReadOnlySpan<Shape2> shapes, Vector2 position, Vector2 displacement,
        out CastHit2D<T> hit, TState state, Func<T, TState, bool> filter) where T : Collider2D
        => Cast(Candidates(scene, state, filter), shapes, position, displacement, out hit);

    private static bool Cast<T, TState>(CollisionCandidates<T, TState> candidates, ReadOnlySpan<Shape2> shapes,
        Vector2 position, Vector2 displacement, out CastHit2D<T> hit) where T : Collider2D
    {
        Collision2D.RequireFinite(position);
        Collision2D.RequireFinite(displacement);
        hit = default;
        if (shapes.IsEmpty || displacement == default)
        {
            return false;
        }

        T? closest = null;
        CastResult2D best = default;
        double time = double.PositiveInfinity;
        foreach (T item in candidates.Items)
        {
            if (candidates.Includes(item) && Collision2D.FindEarlierHit(shapes, position, displacement,
                item.Shapes, item.Position, time, out var result))
            {
                closest = item;
                best = result;
                time = result.Time;
                if (time == 0)
                {
                    break;
                }
            }
        }

        if (closest is null)
        {
            return false;
        }

        hit = new CastHit2D<T>(closest, Collision2D.WithSafePosition(shapes, position, displacement, best, candidates));
        return true;
    }

    public static bool Raycast<T>(this Scene scene, Vector2 origin, Vector2 displacement,
        out RaycastHit2D<T> hit, bool hitFromInside = false, Predicate<T>? filter = null) where T : Collider2D
        => Raycast(Candidates(scene, filter), origin, displacement, out hit, hitFromInside);

    public static bool Raycast<T, TState>(this Scene scene, Vector2 origin, Vector2 displacement,
        out RaycastHit2D<T> hit, TState state, Func<T, TState, bool> filter, bool hitFromInside = false) where T : Collider2D
        => Raycast(Candidates(scene, state, filter), origin, displacement, out hit, hitFromInside);

    private static bool Raycast<T, TState>(CollisionCandidates<T, TState> candidates, Vector2 origin,
        Vector2 displacement, out RaycastHit2D<T> hit, bool hitFromInside) where T : Collider2D
    {
        Collision2D.RequireFinite(origin);
        Collision2D.RequireFinite(displacement);
        hit = default;
        double time = double.PositiveInfinity;
        foreach (T item in candidates.Items)
        {
            if (candidates.Includes(item) && Collision2D.FindRayHit(origin, displacement,
                item.Shapes, item.Position, hitFromInside, time, out var result))
            {
                hit = new RaycastHit2D<T>(item, result);
                time = result.Time;
                if (time == 0)
                {
                    break;
                }
            }
        }

        return time <= 1;
    }
}
