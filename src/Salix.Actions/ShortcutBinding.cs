using System.Collections.Immutable;

namespace Salix.Actions;

/// <summary>The last button must be pressed while all preceding buttons are already held.</summary>
public sealed class ShortcutBinding : ButtonBinding
{
    public ImmutableArray<ButtonBinding> Buttons { get; }

    public ShortcutBinding(params ImmutableArray<ButtonBinding> buttons)
    {
        if (buttons.IsDefault || buttons.Length < 2)
        {
            throw new ArgumentException(SR.ShortcutRequiresModifier, nameof(buttons));
        }
        Buttons = buttons;
    }

    internal override ButtonEvaluator CreateEvaluator() => new ChordEvaluator(Buttons, ordered: true);
}

