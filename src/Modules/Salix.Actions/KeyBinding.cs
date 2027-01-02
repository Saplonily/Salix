using System.Collections.Immutable;

namespace Salix.Actions;

public sealed class KeyBinding : ButtonBinding
{
    public KeyCode Key { get; }

    public KeyBinding(KeyCode key) => Key = key;

    internal override ButtonEvaluator CreateEvaluator() => new KeyEvaluator(Key);

    private sealed class KeyEvaluator : ButtonEvaluator
    {
        private readonly KeyCode _key;

        internal KeyEvaluator(KeyCode key) => _key = key;

        protected override bool Read(in InputStep step) => step.State.IsKeyDown(_key);
    }
}

