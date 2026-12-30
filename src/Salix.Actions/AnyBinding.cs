using System.Collections.Immutable;

namespace Salix.Actions;

/// <summary>One logical button held while any child is held.</summary>
public sealed class AnyBinding : ButtonBinding
{
    public ImmutableArray<ButtonBinding> Buttons { get; }

    public AnyBinding(params ImmutableArray<ButtonBinding> buttons) => Buttons = buttons;

    internal override ButtonEvaluator CreateEvaluator() => new AnyEvaluator(Buttons);

    private sealed class AnyEvaluator : ButtonEvaluator
    {
        private readonly ImmutableArray<ButtonEvaluator> _buttons;

        internal AnyEvaluator(ImmutableArray<ButtonBinding> buttons) => _buttons = CreateAll(buttons);

        protected override bool Read(in InputStep step)
        {
            bool down = false;
            foreach (ButtonEvaluator button in _buttons)
            {
                button.Evaluate(step);
                down |= button.Down;
            }
            return down;
        }
    }
}

