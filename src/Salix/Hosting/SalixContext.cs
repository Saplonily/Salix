namespace Salix;

/// <summary>Aggregate access point for the host platform, rendering device, and input during one run.</summary>
public sealed class SalixContext
{
    private readonly Input? _fixedInput;

    internal SalixContext(IPlatformWindow window, RenderingDevice renderingDevice, Input input, Input? fixedInput)
    {
        Window = window;
        RenderingDevice = renderingDevice;
        Input = input;
        FrameInput = new InputContext(input);
        _fixedInput = fixedInput;
    }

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

    public bool ExitRequested { get; private set; }

    /// <summary>Requests an exit at the start of the next main-loop iteration.</summary>
    public void Exit() => ExitRequested = true;
}
