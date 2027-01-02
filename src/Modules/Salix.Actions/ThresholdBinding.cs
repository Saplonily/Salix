namespace Salix.Actions;

/// <summary>Converts an axis to a button. A negative threshold selects the negative direction.</summary>
public sealed class ThresholdBinding : ButtonBinding
{
    public AxisBinding Axis { get; }
    public float Threshold { get; }

    public ThresholdBinding(AxisBinding axis, float threshold = 0.5f)
    {
        ArgumentNullException.ThrowIfNull(axis);
        if (MathF.Abs(threshold) is not (> 0 and <= 1))
        {
            throw new ArgumentOutOfRangeException(nameof(threshold));
        }
        Axis = axis;
        Threshold = threshold;
    }

    internal override ButtonEvaluator CreateEvaluator() => new Evaluator(Axis.CreateEvaluator(), Threshold);

    private sealed class Evaluator : ButtonEvaluator
    {
        private readonly AxisEvaluator _axis;
        private readonly float _threshold;

        internal Evaluator(AxisEvaluator axis, float threshold)
        {
            _axis = axis;
            _threshold = threshold;
        }

        protected override bool Read(in InputStep step)
        {
            float value = _axis.Evaluate(step).Value;
            return _threshold > 0 ? value >= _threshold : value <= _threshold;
        }
    }
}
