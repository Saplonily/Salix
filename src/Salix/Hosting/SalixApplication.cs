using System.Diagnostics;
using System.Runtime.ExceptionServices;

namespace Salix;

/// <summary>
/// Host application that initializes the platform and graphics backends, dispatches lifecycle callbacks, and tears everything down in a deterministic order.
/// </summary>
public sealed class SalixApplication : IPlatformEventSink, IDisposable
{
    private readonly IPlatformBackend _platformBackend;
    private readonly IGraphicsBackend _graphicsBackend;
    private readonly WindowOptions _windowOptions;
    private readonly GraphicsOptions _graphicsOptions;
    private readonly LoopOptions _loopOptions;

    private IPlatformWindow? _window;
    private RenderingDevice? _renderingDevice;
    private Input? _input;
    private Input? _fixedInput;
    private SalixContext? _context;
    private IDisposable? _timerLease;
    private bool _pendingResize;
    private int _pendingResizeWidth;
    private int _pendingResizeHeight;
    private bool _disposed;

    internal SalixApplication(
        IPlatformBackend platformBackend,
        IGraphicsBackend graphicsBackend,
        WindowOptions windowOptions,
        GraphicsOptions graphicsOptions,
        LoopOptions loopOptions)
    {
        _platformBackend = platformBackend;
        _graphicsBackend = graphicsBackend;
        _windowOptions = windowOptions;
        _graphicsOptions = graphicsOptions;
        _loopOptions = loopOptions;
    }

    public string PlatformName => _platformBackend.Name;

    public string GraphicsName => _graphicsBackend.Name;

    /// <summary>Runs the application until the window closes or the application requests an exit.</summary>
    public void Run(IGameApplication application)
    {
        ArgumentNullException.ThrowIfNull(application);

        Exception? failure = null;

        try
        {
            _platformBackend.Initialize();
            _window = _platformBackend.CreateWindow(_windowOptions);
            _renderingDevice = _graphicsBackend.Initialize(_window, _graphicsOptions);
            _input = new Input();
            double fixedDeltaTime = _loopOptions.FixedUpdateRate > 0.0 ? 1.0 / _loopOptions.FixedUpdateRate : 0.0;
            if (fixedDeltaTime > 0.0 && _loopOptions.MaximumFixedStepsPerFrame > 0 && _loopOptions.MaximumDeltaTime > 0.0)
            {
                _fixedInput = new Input();
            }

            _context = new SalixContext(_window, _renderingDevice, _input, _fixedInput);

            application.OnLoad(_context);

            if (_windowOptions.StartVisible)
            {
                _window.Show();
            }

            _timerLease = TimerResolution.Acquire();
            RunMainLoop(application, fixedDeltaTime);
        }
        catch (Exception exception)
        {
            failure = exception;
        }
        finally
        {
            try
            {
                if (_context is not null)
                {
                    application.OnUnload(_context);
                }
            }
            catch when (failure is not null)
            {
                // Keep the original main-loop exception; a teardown failure must not hide it.
            }
            finally
            {
                Dispose();
            }
        }

        if (failure is not null)
        {
            ExceptionDispatchInfo.Capture(failure).Throw();
        }
    }

    private void RunMainLoop(IGameApplication application, double fixedDeltaTime)
    {
        SalixContext context = _context!;
        IPlatformWindow window = _window!;
        Input input = _input!;

        double accumulator = 0.0;
        double totalTime = 0.0;
        ulong frameCount = 0;

        long lastTicks = Stopwatch.GetTimestamp();

        while (true)
        {
            input.ResetTransientState();
            _platformBackend.PumpEvents(this);

            if (window.IsClosing || context.ExitRequested)
            {
                break;
            }

            ApplyPendingResize(application, context);

            long nowTicks = Stopwatch.GetTimestamp();
            double rawDeltaTime = (nowTicks - lastTicks) / (double)Stopwatch.Frequency;
            lastTicks = nowTicks;
            double deltaTime = Math.Clamp(rawDeltaTime, 0.0, _loopOptions.MaximumDeltaTime);

            if (window.IsMinimized || (!window.IsFocused && _loopOptions.UnfocusedMode == UnfocusedThrottleMode.PauseLoop))
            {
                _fixedInput?.ResetTransientState();
                Thread.Sleep(16);
                continue;
            }

            if (fixedDeltaTime > 0.0)
            {
                accumulator += deltaTime;
                int steps = 0;

                while (accumulator >= fixedDeltaTime && steps < _loopOptions.MaximumFixedStepsPerFrame)
                {
                    application.OnFixedUpdate(context, new FrameTime(fixedDeltaTime, totalTime, 0.0f, frameCount));
                    _fixedInput!.ResetTransientState();
                    accumulator -= fixedDeltaTime;
                    totalTime += fixedDeltaTime;
                    steps++;
                }

                if (steps == _loopOptions.MaximumFixedStepsPerFrame && accumulator >= fixedDeltaTime)
                {
                    accumulator %= fixedDeltaTime;
                }
            }
            else
            {
                // Without fixed steps the total time still advances by the real frame interval, keeping TotalSeconds meaningful.
                totalTime += deltaTime;
            }

            float interpolationAlpha = fixedDeltaTime > 0.0 ? (float)(accumulator / fixedDeltaTime) : 0.0f;
            application.OnUpdate(context, new FrameTime(deltaTime, totalTime, interpolationAlpha, frameCount));

            if (window.ClientWidth > 0 && window.ClientHeight > 0)
            {
                application.OnRender(context, new FrameTime(deltaTime, totalTime, interpolationAlpha, frameCount));
                _graphicsBackend.Present(_graphicsOptions.VerticalSync);
                frameCount++;
            }

            double effectiveLimit = ResolveEffectiveFrameRateLimit(window.IsFocused, _loopOptions);
            if (effectiveLimit > 0.0 && _graphicsOptions.VerticalSync == VerticalSyncMode.Off)
            {
                long targetFrameTicks = (long)(Stopwatch.Frequency / effectiveLimit);
                WaitUntil(lastTicks + targetFrameTicks);
            }
        }
    }

    private void ApplyPendingResize(IGameApplication application, SalixContext context)
    {
        if (!_pendingResize)
        {
            return;
        }

        _pendingResize = false;
        int width = _pendingResizeWidth;
        int height = _pendingResizeHeight;

        _graphicsBackend.ResizeBackbuffer(width, height);
        application.OnResize(context, width, height);
    }

    private static double ResolveEffectiveFrameRateLimit(bool isFocused, LoopOptions options)
    {
        if (!isFocused && options.UnfocusedMode == UnfocusedThrottleMode.CapFrameRate)
        {
            return options.UnfocusedFrameRate;
        }

        return options.TargetFrameRate;
    }

    /// <summary>Hybrid wait: a coarse sleep first, then spinning during the last two milliseconds, balancing accuracy and CPU usage.</summary>
    private static void WaitUntil(long targetTicks)
    {
        while (true)
        {
            long nowTicks = Stopwatch.GetTimestamp();
            if (nowTicks >= targetTicks)
            {
                return;
            }

            double remainingMilliseconds = (targetTicks - nowTicks) * 1000.0 / Stopwatch.Frequency;
            if (remainingMilliseconds > 2.0)
            {
                Thread.Sleep((int)(remainingMilliseconds - 1.5));
            }
            else
            {
                Thread.SpinWait(1);
            }
        }
    }

    void IPlatformEventSink.OnWindowResized(int width, int height)
    {
        if (width <= 0 || height <= 0)
        {
            return;
        }

        _pendingResize = true;
        _pendingResizeWidth = width;
        _pendingResizeHeight = height;
    }

    // Focus, minimized, and closing state come from the live IPlatformWindow properties, so only the input state needs work here.
    void IPlatformEventSink.OnWindowFocusChanged(bool focused)
    {
        if (!focused)
        {
            // A window that loses focus stops receiving releases for held keys and buttons, so drop that state instead of
            // reporting it as still held when focus returns.
            _input!.ClearHeldState();
            _fixedInput?.ClearHeldState();
            _fixedInput?.ResetTransientState();
        }
    }

    void IPlatformEventSink.OnWindowMinimized(bool minimized)
    {
        if (minimized)
        {
            _fixedInput?.ResetTransientState();
        }
    }

    void IPlatformEventSink.OnWindowClosing()
    {
    }

    void IPlatformEventSink.OnKeyEvent(KeyCode key, bool isDown, bool isRepeat)
    {
        _input!.ApplyKeyEvent(key, isDown, isRepeat);
        _fixedInput?.ApplyKeyEvent(key, isDown, isRepeat);
    }

    void IPlatformEventSink.OnTextInput(uint utf32CodePoint)
    {
        _input!.ApplyTextInput(utf32CodePoint);
        _fixedInput?.ApplyTextInput(utf32CodePoint);
    }

    void IPlatformEventSink.OnMouseMove(float x, float y)
    {
        _input!.ApplyMouseMove(x, y);
        _fixedInput?.ApplyMouseMove(x, y, preserveMotion: true);
    }

    void IPlatformEventSink.OnMouseMoveRelative(float deltaX, float deltaY)
    {
        _input!.ApplyRelativeMouseMove(deltaX, deltaY);
        _fixedInput?.ApplyRelativeMouseMove(deltaX, deltaY);
    }

    void IPlatformEventSink.OnMouseButton(MouseButton button, bool isDown)
    {
        _input!.ApplyMouseButton(button, isDown);
        _fixedInput?.ApplyMouseButton(button, isDown);
    }

    void IPlatformEventSink.OnMouseWheel(float deltaX, float deltaY)
    {
        _input!.ApplyMouseWheel(deltaX, deltaY);
        _fixedInput?.ApplyMouseWheel(deltaX, deltaY);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        _timerLease?.Dispose();
        _timerLease = null;

        _graphicsBackend.Dispose();
        _window?.Dispose();
        _window = null;
        _platformBackend.Dispose();
    }
}
