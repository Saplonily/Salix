using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;

namespace Salix.Actions;

internal readonly struct StickSample
{
    internal readonly AxisSample X;
    internal readonly AxisSample Y;
    internal Vector2 Value => new(X.Value, Y.Value);
    internal long ActivatedAt => Math.Max(X.ActivatedAt, Y.ActivatedAt);

    internal StickSample(AxisSample x, AxisSample y)
    {
        X = x;
        Y = y;
    }
}

