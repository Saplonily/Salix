using System.Collections.Immutable;
using System.Numerics;
using System.Runtime.InteropServices;

namespace Salix.Actions;

public enum ActionEventKind
{
    Pressed,
    Released,
    ValueChanged
}

