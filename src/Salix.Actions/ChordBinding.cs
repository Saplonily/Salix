using System.Collections.Immutable;

namespace Salix.Actions;

/// <summary>All buttons must be held, in any order.</summary>
public sealed class ChordBinding : ButtonBinding
{
    public ImmutableArray<ButtonBinding> Buttons { get; }

    public ChordBinding(params ImmutableArray<ButtonBinding> buttons) => Buttons = buttons;

    internal override ButtonEvaluator CreateEvaluator() => new ChordEvaluator(Buttons, ordered: false);
}

