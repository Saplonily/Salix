namespace Salix;

/// <summary>Throttling behavior while the window is unfocused.</summary>
public enum UnfocusedThrottleMode
{
    /// <summary>Keeps running at full speed.</summary>
    None = 0,

    /// <summary>Caps the frame rate at <see cref="LoopOptions.UnfocusedFrameRate"/>.</summary>
    CapFrameRate = 1,

    /// <summary>Only pumps platform messages and pauses fixed updates, variable updates, and rendering.</summary>
    PauseLoop = 2
}

