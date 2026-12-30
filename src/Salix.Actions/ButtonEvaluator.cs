using System.Collections.Immutable;

namespace Salix.Actions;

internal abstract class ButtonEvaluator
{
    internal bool Down { get; private set; }
    internal bool Changed { get; private set; }
    internal long ActivatedAt { get; private set; }

    internal static ImmutableArray<ButtonEvaluator> CreateAll(ImmutableArray<ButtonBinding> buttons)
        => buttons.Instantiate(static button => button.CreateEvaluator());

    internal void Evaluate(in InputStep step)
    {
        bool down = Read(step);
        Changed = down != Down;
        if (Changed && down)
        {
            ActivatedAt = step.Order;
        }
        Down = down;
    }

    protected abstract bool Read(in InputStep step);
}

