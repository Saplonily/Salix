namespace Salix;

/// <summary>Frame loop options.</summary>
public sealed class LoopOptions
{
    /// <summary>Fixed logic update rate in Hz. The default of 0 disables fixed updates.</summary>
    public double FixedUpdateRate { get; set; }

    /// <summary>Maximum number of fixed steps per frame, which prevents a spiral of death.</summary>
    public int MaximumFixedStepsPerFrame { get; set; } = 8;

    /// <summary>Software frame rate limit in FPS; 0 means unlimited.</summary>
    public double TargetFrameRate { get; set; } = 0.0;

    /// <summary>Maximum delta time per frame in seconds; larger values are clamped to avoid time jumps after debugging breakpoints.</summary>
    public double MaximumDeltaTime { get; set; } = 0.25;

    public UnfocusedThrottleMode UnfocusedMode { get; set; } = UnfocusedThrottleMode.None;

    public double UnfocusedFrameRate { get; set; } = 15.0;

    internal LoopOptions Copy() => (LoopOptions)MemberwiseClone();
}

