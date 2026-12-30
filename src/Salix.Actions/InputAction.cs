using System.Collections.Immutable;
using System.Numerics;
using System.Runtime.InteropServices;

namespace Salix.Actions;

public abstract class InputAction
{
    private protected InputAction() { }

    internal bool Registered { get; set; }
    internal abstract void Evaluate(in InputStep step, List<ActionEvent> events);
}

