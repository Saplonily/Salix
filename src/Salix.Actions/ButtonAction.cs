using System.Collections.Immutable;

namespace Salix.Actions;

public sealed class ButtonAction : InputAction
{
    private ImmutableArray<ButtonEvaluator> _buttons;

    public ButtonBehavior Behavior { get; init; }
    public ImmutableArray<ButtonBinding> Bindings { get; private set; }
    public bool Down { get; private set; }
    public int PressCount { get; private set; }
    public int ReleaseCount { get; private set; }
    public bool Pressed => PressCount != 0;
    public bool Released => ReleaseCount != 0;

    public ButtonAction(params ImmutableArray<ButtonBinding> bindings) => SetBindings(bindings);

    public void SetBindings(params ImmutableArray<ButtonBinding> bindings)
    {
        _buttons = ButtonEvaluator.CreateAll(bindings);
        Bindings = bindings;
    }

    internal override void Evaluate(in InputStep step, List<ActionEvent> events)
    {
        bool wasDown = Down;
        Down = false;
        foreach (ButtonEvaluator button in _buttons)
        {
            button.Evaluate(step);
            Down |= button.Down;
        }
        if (step.IsInitial)
        {
            PressCount = ReleaseCount = 0;
            return;
        }

        if (Behavior == ButtonBehavior.Combined)
        {
            if (Down != wasDown)
            {
                Emit(Down, step.EventIndex, events);
            }
            return;
        }

        foreach (ButtonEvaluator button in _buttons)
        {
            if (button.Changed && (button.Down || Behavior == ButtonBehavior.Independent))
            {
                Emit(button.Down, step.EventIndex, events);
            }
        }
        if (Behavior == ButtonBehavior.Retrigger && wasDown && !Down)
        {
            Emit(false, step.EventIndex, events);
        }
    }

    private void Emit(bool pressed, int index, List<ActionEvent> events)
    {
        if (pressed)
        {
            PressCount++;
        }
        else
        {
            ReleaseCount++;
        }
        events.Add(new ActionEvent(this, index, pressed ? ActionEventKind.Pressed : ActionEventKind.Released));
    }
}
