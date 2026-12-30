using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;

namespace Salix.Actions;

internal readonly struct AxisSample
{
    internal readonly float Value;
    internal readonly long ActivatedAt;

    internal AxisSample(float value, long activatedAt)
    {
        Value = value;
        ActivatedAt = activatedAt;
    }
}

