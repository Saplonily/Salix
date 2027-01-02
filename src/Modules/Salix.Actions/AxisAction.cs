using System.Collections.Immutable;
using System.Numerics;

namespace Salix.Actions;

public sealed class AxisAction : InputAction
{
    private ImmutableArray<AxisEvaluator> _axes;

    public ImmutableArray<AxisBinding> Bindings { get; private set; }
    public InputResolution Resolution { get; init; }
    public float Threshold
    {
        get;
        init => field = value is > 0 and <= 1 ? value : throw new ArgumentOutOfRangeException(nameof(value));
    } = 0.5f;
    public float Value { get; private set; }
    public float PreviousValue { get; private set; }
    public int Direction => GetDirection(Value);
    public int PreviousDirection => GetDirection(PreviousValue);
    public bool PressedPositive { get; private set; }
    public bool PressedNegative { get; private set; }

    public AxisAction(params ImmutableArray<AxisBinding> bindings) => SetBindings(bindings);

    public void SetBindings(params ImmutableArray<AxisBinding> bindings)
    {
        _axes = bindings.Instantiate(static axis => axis.CreateEvaluator());
        Bindings = bindings;
    }

    private int GetDirection(float value) => MathF.Abs(value) < Threshold ? 0 : Math.Sign(value);

    internal override void Evaluate(in InputStep step, List<ActionEvent> events)
    {
        AxisSample result = default;
        foreach (AxisEvaluator axis in _axes)
        {
            result = result.Merge(axis.Evaluate(step), Resolution);
        }
        float value = Math.Clamp(result.Value, -1, 1);
        if (step.IsInitial)
        {
            PreviousValue = Value = value;
            PressedPositive = PressedNegative = false;
        }
        else if (value != Value)
        {
            int before = Direction;
            Value = value;
            if (step.AllowsButtonEdges)
            {
                PressedPositive |= before != 1 && Direction == 1;
                PressedNegative |= before != -1 && Direction == -1;
            }
            events.Add(new ActionEvent(this, step.EventIndex));
        }
    }
}

