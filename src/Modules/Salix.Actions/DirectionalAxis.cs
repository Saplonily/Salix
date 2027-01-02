using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;

namespace Salix.Actions;

/// <summary>Opposite digital directions. Each direct binding competes with its own activation order.</summary>
public sealed partial class DirectionalAxis : AxisBinding
{
    public ImmutableArray<ButtonBinding> Negative { get; init; } = [];
    public ImmutableArray<ButtonBinding> Positive { get; init; } = [];
    public OverlapBehavior Overlap { get; init; }

    public DirectionalAxis() { }

    public DirectionalAxis(ButtonBinding negative, ButtonBinding positive)
    {
        Negative = [negative];
        Positive = [positive];
    }

    internal override AxisEvaluator CreateEvaluator() => new Evaluator(this);

}

