using System.Collections.Immutable;

namespace Salix.Actions;

internal sealed class ChordEvaluator : ButtonEvaluator
{
    private readonly ImmutableArray<ButtonEvaluator> _buttons;
    private readonly bool _ordered;

    internal ChordEvaluator(ImmutableArray<ButtonBinding> buttons, bool ordered)
    {
        _buttons = CreateAll(buttons);
        _ordered = ordered;
    }

    protected override bool Read(in InputStep step)
    {
        bool held = !_buttons.IsEmpty;
        bool modifiersReady = true;
        for (int i = 0; i < _buttons.Length; i++)
        {
            ButtonEvaluator button = _buttons[i];
            if (i < _buttons.Length - 1)
            {
                modifiersReady &= button.Down;
            }
            button.Evaluate(step);
            held &= button.Down;
        }
        return held && (!_ordered || Down || (step.AllowsButtonEdges && modifiersReady && _buttons[^1].Changed));
    }
}

