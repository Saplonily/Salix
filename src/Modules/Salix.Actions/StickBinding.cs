using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;

namespace Salix.Actions;

public abstract class StickBinding
{
    private protected StickBinding() { }

    internal abstract StickEvaluator CreateEvaluator();
}

