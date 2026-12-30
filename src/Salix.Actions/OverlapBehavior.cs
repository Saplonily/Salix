using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;

namespace Salix.Actions;

public enum OverlapBehavior
{
    CancelOut,
    TakeOlder,
    TakeNewer
}
