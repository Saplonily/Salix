using System.Collections.Immutable;
using System.Numerics;

namespace Salix.Actions;

/// <summary>How nonzero sources compete. Ties are settled in binding order.</summary>
public enum InputResolution
{
    LastActive,
    Strongest,
    FirstActive,
    Sum
}
