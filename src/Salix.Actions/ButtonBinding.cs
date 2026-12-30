using System.Collections.Immutable;

namespace Salix.Actions;

/// <summary>Reusable button configuration. Each use has independent evaluation history.</summary>
public abstract class ButtonBinding
{
    private protected ButtonBinding() { }

    public static implicit operator ButtonBinding(KeyCode key) => new KeyBinding(key);
    public static implicit operator ButtonBinding(MouseButton button) => new MouseButtonBinding(button);

    internal abstract ButtonEvaluator CreateEvaluator();
}
