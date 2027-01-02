using System.Collections.Immutable;
using System.Numerics;
using System.Runtime.InteropServices;

namespace Salix.Actions;

internal readonly struct InputStep
{
    internal readonly InputState State;
    internal readonly long Order;
    internal readonly int EventIndex;

    internal bool IsInitial => EventIndex < 0;

    // Initial state and cancellation synchronize bindings without a new user activation.
    internal bool AllowsButtonEdges => Order != 0;

    internal InputStep(InputState state, long order, int eventIndex)
    {
        State = state;
        Order = order;
        EventIndex = eventIndex;
    }
}

