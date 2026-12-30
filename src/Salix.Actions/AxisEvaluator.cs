using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;

namespace Salix.Actions;

internal abstract class AxisEvaluator
{
    internal abstract AxisSample Evaluate(in InputStep step);
}

