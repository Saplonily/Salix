using System.Collections.Immutable;
using System.Numerics;

namespace Salix.Actions;

internal static class Resolution
{
    internal static AxisSample Merge(this AxisSample current, AxisSample next, InputResolution mode)
    {
        if (mode == InputResolution.Sum) return new AxisSample(current.Value + next.Value, 0);
        return Prefer(mode, MathF.Abs(current.Value), current.ActivatedAt, MathF.Abs(next.Value), next.ActivatedAt)
            ? next : current;
    }

    internal static StickSample Merge(this StickSample current, StickSample next, InputResolution mode, StickResolution scope)
    {
        if (scope == StickResolution.PerAxis || mode == InputResolution.Sum)
        {
            return new StickSample(current.X.Merge(next.X, mode), current.Y.Merge(next.Y, mode));
        }
        return Prefer(mode, current.Value.LengthSquared(), current.ActivatedAt, next.Value.LengthSquared(), next.ActivatedAt)
            ? next : current;
    }

    private static bool Prefer(InputResolution mode, float strength, long order, float nextStrength, long nextOrder)
        => nextStrength != 0 && (strength == 0 ||
            (mode == InputResolution.LastActive && nextOrder > order) ||
            (mode == InputResolution.Strongest && nextStrength > strength));
}

