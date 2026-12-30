using System.Collections.Immutable;

namespace Salix.Actions;

public enum ButtonBehavior
{
    /// <summary>Press on the first held binding and release on the last release.</summary>
    Combined,
    /// <summary>Report every direct binding's press and release.</summary>
    Independent,
    /// <summary>Report every new press but only the last release.</summary>
    Retrigger
}

