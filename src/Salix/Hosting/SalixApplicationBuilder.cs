namespace Salix;

/// <summary>Assembles the platform backend, graphics backend, and run options through a fluent configuration.</summary>
public sealed class SalixApplicationBuilder
{
    private readonly WindowOptions _windowOptions = new();
    private readonly GraphicsOptions _graphicsOptions = new();
    private readonly LoopOptions _loopOptions = new();

    private IPlatformBackend? _platformBackend;
    private IGraphicsBackend? _graphicsBackend;

    private SalixApplicationBuilder()
    {
    }

    /// <summary>Creates a builder without platform or graphics backends.</summary>
    public static SalixApplicationBuilder Create() => new();

    public SalixApplicationBuilder UsePlatform(IPlatformBackend backendInstance)
    {
        ArgumentNullException.ThrowIfNull(backendInstance);
        _platformBackend = backendInstance;
        return this;
    }

    public SalixApplicationBuilder UseGraphics(IGraphicsBackend backendInstance)
    {
        ArgumentNullException.ThrowIfNull(backendInstance);
        _graphicsBackend = backendInstance;
        return this;
    }

    public SalixApplicationBuilder ConfigureWindow(Action<WindowOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        configure(_windowOptions);
        return this;
    }

    public SalixApplicationBuilder ConfigureGraphics(Action<GraphicsOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        configure(_graphicsOptions);
        return this;
    }

    public SalixApplicationBuilder ConfigureLoop(Action<LoopOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        configure(_loopOptions);
        return this;
    }

    /// <exception cref="InvalidOperationException">A platform or graphics backend has not been configured.</exception>
    public SalixApplication Build()
    {
        if (_platformBackend is null || _graphicsBackend is null)
        {
            throw new InvalidOperationException(SR.ExplicitBackendsRequired);
        }

        if (!double.IsFinite(_loopOptions.FixedUpdateRate) || _loopOptions.FixedUpdateRate < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(LoopOptions.FixedUpdateRate), SR.InvalidFixedUpdateRate);
        }

        return new SalixApplication(_platformBackend, _graphicsBackend, _windowOptions.Copy(), _graphicsOptions.Copy(), _loopOptions.Copy());
    }
}
