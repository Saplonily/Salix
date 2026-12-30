namespace Salix;

/// <summary>Timing information for one callback invocation.</summary>
/// <param name="DeltaSeconds">Time step of this call: the fixed step for fixed updates, the real frame interval for updates and rendering.</param>
/// <param name="TotalSeconds">Seconds elapsed since the main loop started.</param>
/// <param name="InterpolationAlpha">Value in [0, 1] that is meaningful only inside <see cref="IGameApplication.OnRender"/>.</param>
/// <param name="FrameCount">Number of rendered frames so far.</param>
public readonly record struct FrameTime(
    double DeltaSeconds,
    double TotalSeconds,
    float InterpolationAlpha,
    ulong FrameCount
);
