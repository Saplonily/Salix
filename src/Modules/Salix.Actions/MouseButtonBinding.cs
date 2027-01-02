using System.Collections.Immutable;

namespace Salix.Actions;

public sealed class MouseButtonBinding : ButtonBinding
{
    public MouseButton Button { get; }

    public MouseButtonBinding(MouseButton button) => Button = button;

    internal override ButtonEvaluator CreateEvaluator() => new MouseEvaluator(Button);

    private sealed class MouseEvaluator : ButtonEvaluator
    {
        private readonly MouseButton _button;

        internal MouseEvaluator(MouseButton button) => _button = button;

        protected override bool Read(in InputStep step) => step.State.IsMouseButtonDown(_button);
    }
}

