namespace Salix;

/// <summary>Aggregate access point for the host platform, rendering device, and input during one run.</summary>
public sealed class SalixContext
{
    private readonly Input? _fixedInput;
    private FramePacing _pacing;

    internal SalixContext(IPlatformWindow window, RenderingDevice renderingDevice, Input input, Input? fixedInput,
        double fixedUpdateRate, FramePacing pacing, CancellationToken sessionCancellationToken)
    {
        SessionCancellationToken = sessionCancellationToken;
        Window = window;
        RenderingDevice = renderingDevice;
        Input = input;
        FrameInput = new InputContext(input);
        _fixedInput = fixedInput;
        FixedUpdateRate = fixedUpdateRate;
        _pacing = pacing;
    }

    internal FramePacing RequestedPacing => _pacing;

    /// <summary>Requested software limit in FPS. Zero disables it. Changes take effect at the next frame boundary.</summary>
    public double TargetFrameRate
    {
        get => _pacing.TargetFrameRate;
        set => _pacing.TargetFrameRate = value;
    }

    /// <summary>Requested presentation mode from the next frame onward. VSync suppresses software pacing.</summary>
    public VerticalSyncMode VerticalSync
    {
        get => _pacing.VerticalSync;
        set => _pacing.VerticalSync = value;
    }

    public UnfocusedThrottleMode UnfocusedMode
    {
        get => _pacing.UnfocusedMode;
        set => _pacing.UnfocusedMode = value;
    }

    public double UnfocusedFrameRate
    {
        get => _pacing.UnfocusedFrameRate;
        set => _pacing.UnfocusedFrameRate = value;
    }

    /// <summary>Simulation rate in Hz for this session, or zero if fixed updates are disabled.</summary>
    public double FixedUpdateRate { get; }

    /// <summary>Elapsed time in seconds from the start of the last presented frame through rendering, excluding Present and driver pacing. Zero before the first present.</summary>
    public double LastFrameWorkSeconds { get; internal set; }

    public IPlatformWindow Window { get; }

    public RenderingDevice RenderingDevice { get; }

    /// <summary>Raw frame input shared by all callbacks in a frame, including every fixed step.</summary>
    public Input Input { get; }

    /// <summary>A view of <see cref="Input"/> for the current frame.</summary>
    public InputContext FrameInput { get; }

    /// <summary>Input accumulated since the last fixed update or discard, or an empty view when fixed updates are disabled.</summary>
    public InputContext FixedInput => _fixedInput is null ? InputContext.Empty : new InputContext(_fixedInput);

    /// <summary>Clears transient fixed-step input, preserving held controls, pointer position and the entire frame input.</summary>
    public void DiscardPendingFixedInput() => _fixedInput?.ResetTransientState();

    /// <summary>Canceled when session teardown starts, before <see cref="Game.OnUnload"/>. Suspension does not cancel it.</summary>
    public CancellationToken SessionCancellationToken { get; }

    public bool IsSuspended { get; internal set; }

    public bool ExitRequested { get; private set; }

    /// <summary>Requests an exit without interrupting the current frame.</summary>
    public void Exit() => ExitRequested = true;
}
