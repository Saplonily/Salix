using System.Collections.Immutable;
using System.Numerics;
using System.Runtime.InteropServices;

namespace Salix.Actions;

/// <summary>Advances a set of actions together, once per frame or once per fixed step.</summary>
public class InputActions
{
    private readonly List<InputAction> _actions = [];
    private readonly List<ActionEvent> _events = [];
    private long _order;

    /// <summary>Transitions in source event order, then registration order. Valid until the next update.</summary>
    public ReadOnlySpan<ActionEvent> Events => CollectionsMarshal.AsSpan(_events);

    public T Add<T>(T action) where T : InputAction
    {
        ArgumentNullException.ThrowIfNull(action);
        if (action.Registered)
        {
            throw new InvalidOperationException(SR.AlreadyRegistered);
        }
        action.Registered = true;
        _actions.Add(action);
        return action;
    }

    public void Update(InputContext input)
    {
        _events.Clear();
        InputState state = input.InitialState;
        Evaluate(new InputStep(state, 0, -1));

        InputEventCollection events = input.Events;
        for (int i = 0; i < events.Count; i++)
        {
            InputEvent item = events[i];
            if (!state.Apply(item)) continue;
            long order = item.Kind == InputEventKind.MouseButtonCancel ? 0 : ++_order;
            Evaluate(new InputStep(state, order, i));
        }
    }

    private void Evaluate(in InputStep step)
    {
        foreach (InputAction action in _actions)
        {
            action.Evaluate(step, _events);
        }
    }
}
