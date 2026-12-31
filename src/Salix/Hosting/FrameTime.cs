namespace Salix;

/// <summary>Timing information for one callback invocation.</summary>
/// <param name="DeltaSeconds">Time step of this call: the fixed step for fixed updates, the clamped frame interval for updates and rendering.</param>
/// <param name="TotalSeconds">Simulation time in seconds, excluding suspended time.</param>
/// <param name="InterpolationAlpha">Fraction of the next fixed step available for render interpolation.</param>
/// <param name="FrameCount">Number of rendered frames so far.</param>
public readonly record struct FrameTime(
    double DeltaSeconds,
    double TotalSeconds,
    float InterpolationAlpha,
    ulong FrameCount
);
