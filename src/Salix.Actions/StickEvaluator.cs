using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;

namespace Salix.Actions;

internal abstract class StickEvaluator
{
    internal abstract StickSample Evaluate(in InputStep step);
}

