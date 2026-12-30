using System.Collections.Immutable;
using System.Numerics;

namespace Salix.Actions;

public sealed class StickAction : InputAction
{
    private ImmutableArray<StickEvaluator> _sticks;

    public ImmutableArray<StickBinding> Bindings { get; private set; }
    public InputResolution Resolution { get; init; }
    public StickResolution Scope { get; init; }
    public bool ClampMagnitude { get; init; } = true;
    public Vector2 Value { get; private set; }
    public Vector2 PreviousValue { get; private set; }

    public StickAction(params ImmutableArray<StickBinding> bindings) => SetBindings(bindings);

    public void SetBindings(params ImmutableArray<StickBinding> bindings)
    {
        _sticks = bindings.Instantiate(static stick => stick.CreateEvaluator());
        Bindings = bindings;
    }

    internal override void Evaluate(in InputStep step, List<ActionEvent> events)
    {
        StickSample result = default;
        foreach (StickEvaluator stick in _sticks)
        {
            result = result.Merge(stick.Evaluate(step), Resolution, Scope);
        }
        Vector2 value = result.Value;
        if (ClampMagnitude && value.LengthSquared() > 1)
        {
            value = Vector2.Normalize(value);
        }
        if (step.IsInitial)
        {
            PreviousValue = Value = value;
        }
        else if (value != Value)
        {
            Value = value;
            events.Add(new ActionEvent(this, step.EventIndex));
        }
    }
}

