namespace Salix;

/// <summary>Requested policy copied by value at the start of each running frame.</summary>
internal struct FramePacing
{
    internal FramePacing(LoopOptions loop, GraphicsOptions graphics)
    {
        TargetFrameRate = loop.TargetFrameRate;
        VerticalSync = graphics.VerticalSync;
        UnfocusedMode = loop.UnfocusedMode;
        UnfocusedFrameRate = loop.UnfocusedFrameRate;
    }

    internal double TargetFrameRate
    {
        get;
        set => field = double.IsFinite(value) && value >= 0 ? value
            : throw new ArgumentOutOfRangeException(nameof(TargetFrameRate), SR.InvalidTargetFrameRate);
    }

    internal VerticalSyncMode VerticalSync
    {
        get;
        set => field = Enum.IsDefined(value) ? value : throw new ArgumentOutOfRangeException(nameof(VerticalSync));
    }

    internal UnfocusedThrottleMode UnfocusedMode
    {
        get;
        set => field = Enum.IsDefined(value) ? value : throw new ArgumentOutOfRangeException(nameof(UnfocusedMode));
    }

    internal double UnfocusedFrameRate
    {
        get;
        set => field = double.IsFinite(value) && value > 0 ? value
            : throw new ArgumentOutOfRangeException(nameof(UnfocusedFrameRate), SR.InvalidUnfocusedFrameRate);
    }
}
