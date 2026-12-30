using System.Collections.Immutable;

namespace Salix.Actions;

public sealed partial class DirectionalAxis
{
    private sealed class Evaluator : AxisEvaluator
    {
        private readonly ImmutableArray<ButtonEvaluator> _negative;
        private readonly ImmutableArray<ButtonEvaluator> _positive;
        private readonly OverlapBehavior _overlap;

        internal Evaluator(DirectionalAxis binding)
        {
            _negative = ButtonEvaluator.CreateAll(binding.Negative);
            _positive = ButtonEvaluator.CreateAll(binding.Positive);
            _overlap = binding.Overlap;
        }

        internal override AxisSample Evaluate(in InputStep step)
        {
            AxisSample negative = EvaluateSide(_negative, -1, step);
            AxisSample positive = EvaluateSide(_positive, 1, step);
            if (negative.Value == 0) return positive;
            if (positive.Value == 0) return negative;
            if (_overlap == OverlapBehavior.CancelOut) return default;
            return Prefer(positive.ActivatedAt, negative.ActivatedAt) ? positive : negative;
        }

        private AxisSample EvaluateSide(ImmutableArray<ButtonEvaluator> buttons, float value, in InputStep step)
        {
            AxisSample selected = default;
            foreach (ButtonEvaluator button in buttons)
            {
                button.Evaluate(step);
                if (button.Down && (selected.Value == 0 || Prefer(button.ActivatedAt, selected.ActivatedAt)))
                {
                    // A release can uncover a held direction, but must not give it a new activation.
                    selected = new AxisSample(value, button.ActivatedAt);
                }
            }
            return selected;
        }

        private bool Prefer(long candidate, long current) => _overlap == OverlapBehavior.TakeOlder
            ? candidate < current : candidate > current;
    }
}
