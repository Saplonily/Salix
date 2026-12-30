using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;

namespace Salix.Actions;

public abstract class AxisBinding
{
    private protected AxisBinding() { }

    internal abstract AxisEvaluator CreateEvaluator();
}

