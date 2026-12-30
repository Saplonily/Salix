using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;

namespace Salix.Actions;

public sealed class DirectionalStick : StickBinding
{
    public required AxisBinding X { get; init; }
    public required AxisBinding Y { get; init; }

    public DirectionalStick() { }

    [SetsRequiredMembers]
    public DirectionalStick(AxisBinding x, AxisBinding y)
    {
        X = x;
        Y = y;
    }

    internal override StickEvaluator CreateEvaluator() => new Evaluator(X, Y);

    private sealed class Evaluator : StickEvaluator
    {
        private readonly AxisEvaluator _x;
        private readonly AxisEvaluator _y;

        internal Evaluator(AxisBinding x, AxisBinding y)
        {
            ArgumentNullException.ThrowIfNull(x);
            ArgumentNullException.ThrowIfNull(y);
            _x = x.CreateEvaluator();
            _y = y.CreateEvaluator();
        }

        internal override StickSample Evaluate(in InputStep step) => new(_x.Evaluate(step), _y.Evaluate(step));
    }
}

