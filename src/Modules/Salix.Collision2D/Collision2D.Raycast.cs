using System.Numerics;

namespace Salix.Collision;

public static partial class Collision2D
{
    public static bool Raycast(Vector2 origin, Vector2 displacement, Box2 target,
        out RaycastResult2D hit, bool hitFromInside = false)
        => Raycast(origin, displacement, ContactRegion.Between(origin, target), target.IsEmpty, hitFromInside, out hit);

    public static bool Raycast(Vector2 origin, Vector2 displacement, Circle2 target,
        out RaycastResult2D hit, bool hitFromInside = false)
        => Raycast(origin, displacement, ContactRegion.Between(origin, target), target.IsEmpty, hitFromInside, out hit);

    private static bool Raycast(Vector2 origin, Vector2 displacement, in ContactRegion region, bool empty,
        bool hitFromInside, out RaycastResult2D hit)
    {
        RequireFinite(origin);
        RequireFinite(displacement);
        hit = default;
        if (empty || !region.Raycast(displacement, hitFromInside, out double time, out Vector2 normal))
        {
            return false;
        }

        hit = new RaycastResult2D(time, normal, At(origin, displacement, time), 0);
        return true;
    }

    /// <summary>Tests a finite displacement. An optional interior hit has zero fraction and normal.</summary>
    public static bool Raycast(Vector2 origin, Vector2 displacement, Shape2 target,
        out RaycastResult2D hit, bool hitFromInside = false)
        => Raycast(origin, displacement, ContactRegion.Between(origin, target), target.IsEmpty, hitFromInside, out hit);

    public static bool Raycast(Vector2 origin, Vector2 displacement, ReadOnlySpan<Shape2> targets,
        out RaycastResult2D hit, bool hitFromInside = false, Vector2 targetPosition = default)
    {
        RequireFinite(origin);
        RequireFinite(displacement);
        RequireFinite(targetPosition);
        return FindRayHit(origin, displacement, targets, targetPosition, hitFromInside, double.PositiveInfinity, out hit);
    }

    internal static bool FindRayHit(Vector2 origin, Vector2 displacement, ReadOnlySpan<Shape2> targets,
        Vector2 targetPosition, bool hitFromInside, double bestTime, out RaycastResult2D hit)
    {
        hit = default;
        bool found = false;
        for (int i = 0; i < targets.Length; i++)
        {
            Shape2 target = targets[i].Translated(targetPosition);
            if (target.IsEmpty)
            {
                continue;
            }

            ContactRegion region = ContactRegion.Between(origin, target);
            if (region.Raycast(displacement, hitFromInside, out double time, out Vector2 normal) && time < bestTime)
            {
                bestTime = time;
                hit = new RaycastResult2D(time, normal, At(origin, displacement, time), i);
                found = true;
                if (time == 0)
                {
                    break;
                }
            }
        }

        return found;
    }
}
