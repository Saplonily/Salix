using System.Collections.Immutable;
using System.Numerics;
using System.Runtime.InteropServices;

namespace Salix.Actions;

internal readonly struct InputStep
{
    internal readonly InputState State;
    internal readonly long Order;
    internal readonly int EventIndex;

    // Held inputs discovered at the beginning of a window have no observed activation order.
    internal bool IsInitial => Order == 0;

    internal InputStep(InputState state, long order, int eventIndex)
    {
        State = state;
        Order = order;
        EventIndex = eventIndex;
    }
}

