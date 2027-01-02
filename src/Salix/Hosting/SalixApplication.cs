using System.Diagnostics;
using System.Runtime.ExceptionServices;

namespace Salix;

/// <summary>Owns a single game session. Drive and dispose it on the thread that calls <see cref="Start"/>.</summary>
public sealed class SalixApplication : IPlatformEventSink, IDisposable
{
    private readonly IPlatformBackend _platformBackend;
    private readonly IGraphicsBackend _graphicsBackend;
    private readonly WindowOptions _windowOptions;
    private readonly GraphicsOptions _graphicsOptions;
    private readonly LoopOptions _loopOptions;
    private FramePacing _framePacing;

    private readonly CancellationTokenSource _sessionCancellation = new();
    private readonly Input _input = new();
    private Input? _fixedInput;
    private long _lastContactId;
    private IPlatformWindow? _window;
    private Game? _game;
    private GameSynchronizationContext? _synchronizationContext;
    private bool _busy;
    private double _fixedDeltaTime;
    private double _accumulator;
    private double _totalTime;
    private ulong _frameCount;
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
        _framePacing = new FramePacing(loopOptions, graphicsOptions);
    }

    public string PlatformName => _platformBackend.Name;

    public string GraphicsName => _graphicsBackend.Name;

    /// <summary>
    /// The session's game-thread context, available after Start. Post queues work for a running tick;
    /// Send is synchronous and supported only on the game thread. Posts are discarded on shutdown.
    /// </summary>
    public SynchronizationContext SynchronizationContext => _synchronizationContext
        ?? throw new InvalidOperationException(SR.ApplicationNotStarted);

    /// <summary>Whether the session is accepting frames, including event-only ticks while the window is paused.</summary>
    public bool IsRunning => _game is not null && !IsSuspended && !ExitRequested;

    public bool IsSuspended => _game?.Context.IsSuspended ?? false;

    public bool ExitRequested => _game is not null && (_game.Context.ExitRequested || _window!.IsClosing);

    /// <summary>Whether the window suppresses updates and rendering. Keep ticking to receive platform events.</summary>
    public bool IsWindowPaused => _window is not null && (_window.IsMinimized ||
        (!_window.IsFocused && _framePacing.UnfocusedMode == UnfocusedThrottleMode.PauseLoop));

    /// <summary>Suggested software limit in FPS for the driver, or zero when uncapped. Tick does not wait.</summary>
    public double FrameRateLimit
    {
        get
        {
            if (_framePacing.VerticalSync != VerticalSyncMode.Off)
            {
                return 0;
            }

            return _window is not null && !_window.IsFocused && _framePacing.UnfocusedMode == UnfocusedThrottleMode.CapFrameRate
                ? _framePacing.UnfocusedFrameRate
                : _framePacing.TargetFrameRate;
        }
    }

    /// <summary>Initializes the backends and loads the game without advancing a frame. A session can start only once.</summary>
    public void Start(Game game)
    {
        ArgumentNullException.ThrowIfNull(game);
        ObjectDisposedException.ThrowIf(_disposed, this);
        GameSynchronizationContext synchronizationContext = new();
        if (Interlocked.CompareExchange(ref _synchronizationContext, synchronizationContext, null) is not null)
        {
            throw new InvalidOperationException(SR.ApplicationAlreadyStarted);
        }

        _busy = true;
        try
        {
            _platformBackend.Initialize();
            _window = _platformBackend.CreateWindow(_windowOptions);
            RenderingDevice device = _graphicsBackend.Initialize(_window, _graphicsOptions);
            _fixedDeltaTime = _loopOptions.FixedUpdateRate > 0.0 ? 1.0 / _loopOptions.FixedUpdateRate : 0.0;
            if (_fixedDeltaTime > 0.0 && _loopOptions.MaximumFixedStepsPerFrame > 0 && _loopOptions.MaximumDeltaTime > 0.0)
            {
                _fixedInput = new Input();
            }

            game.Bind(new SalixContext(_window, device, _input, _fixedInput, _loopOptions.FixedUpdateRate, _framePacing,
                _sessionCancellation.Token));
            _game = game;
            using (synchronizationContext.Enter())
            {
                game.InvokeLoad();
            }
            if (_windowOptions.StartVisible)
            {
                _window.Show();
            }
        }
        catch
        {
            Shutdown(suppressErrors: true);
            throw;
        }
        _busy = false;
    }

    /// <summary>Advances one frame without pacing. A suspended session skips the frame entirely.</summary>
    /// <param name="deltaSeconds">Finite, nonnegative elapsed time, excluding time spent suspended.</param>
    /// <returns>False when exit was requested or the window is closing. The driver must still dispose the session.</returns>
    public bool Tick(double deltaSeconds)
    {
        Game game = RequireGame();
        if (!double.IsFinite(deltaSeconds) || deltaSeconds < 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(deltaSeconds), SR.InvalidFrameDelta);
        }

        _busy = true;
        try
        {
            if (IsRunning)
            {
                RunFrame(game, deltaSeconds);
            }
            return !ExitRequested;
        }
        catch
        {
            Shutdown(suppressErrors: true);
            throw;
        }
        finally
        {
            _busy = false;
        }
    }

    /// <summary>Clears input and pauses the session without unloading the game.</summary>
    public void Suspend() => SetSuspended(true);

    /// <summary>Resumes the same session. Reset the driver's time baseline before the next tick.</summary>
    public void Resume() => SetSuspended(false);

    /// <summary>Requests exit between frames, even while suspended. The driver still owns disposal.</summary>
    public void RequestExit() => RequireGame().Exit();

    private void SetSuspended(bool suspended)
    {
        Game game = RequireGame();
        if (IsSuspended == suspended || ExitRequested)
        {
            return;
        }

        _busy = true;
        game.Context.IsSuspended = suspended;
        try
        {
            using var scope = _synchronizationContext!.Enter();
            if (suspended)
            {
                _input.Reset();
                _fixedInput?.Reset();
                game.InvokeSuspend();
            }
            else
            {
                game.InvokeResume();
            }
        }
        catch
        {
            Shutdown(suppressErrors: true);
            throw;
        }
        _busy = false;
    }

    private Game RequireGame()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        CheckAccess();
        return _game ?? throw new InvalidOperationException(SR.ApplicationNotStarted);
    }

    private void CheckAccess()
    {
        if (_busy || (_synchronizationContext is not null && !_synchronizationContext.IsOwnerThread))
        {
            throw new InvalidOperationException(SR.InvalidSessionAccess);
        }
    }

    private void RunFrame(Game game, double deltaSeconds)
    {
        long start = Stopwatch.GetTimestamp();
        _framePacing = game.Context.RequestedPacing;
        _input.ResetTransientState();
        _platformBackend.PumpEvents(this);
        _input.TimestampSeconds = InputTime();
        if (_fixedInput is not null) _fixedInput.TimestampSeconds = _input.TimestampSeconds;
        if (ExitRequested)
        {
            return;
        }

        if (_pendingResize)
        {
            _pendingResize = false;
            int width = _pendingResizeWidth;
            int height = _pendingResizeHeight;
            _graphicsBackend.ResizeBackbuffer(width, height);
            using var scope = _synchronizationContext!.Enter();
            game.InvokeResize(width, height);
        }

        using (_synchronizationContext!.Enter())
        {
            _synchronizationContext.DispatchPending();
            if (IsWindowPaused)
            {
                _fixedInput?.ResetTransientState();
                return;
            }

            FrameTime time = UpdateGame(game, deltaSeconds);
            if (_window!.ClientWidth <= 0 || _window.ClientHeight <= 0) return;
            game.InvokeRender(time);
        }
        long rendered = Stopwatch.GetTimestamp();
        _graphicsBackend.Present(_framePacing.VerticalSync);
        game.Context.LastFrameWorkSeconds = Stopwatch.GetElapsedTime(start, rendered).TotalSeconds;
        _frameCount++;
    }

    private FrameTime UpdateGame(Game game, double deltaSeconds)
    {
        double deltaTime = Math.Clamp(deltaSeconds, 0.0, _loopOptions.MaximumDeltaTime);
        if (_fixedDeltaTime > 0.0)
        {
            _accumulator += deltaTime;
            int steps = 0;
            while (_accumulator >= _fixedDeltaTime && steps < _loopOptions.MaximumFixedStepsPerFrame)
            {
                game.InvokeFixedUpdate(new FrameTime(_fixedDeltaTime, _totalTime, 0.0f, _frameCount));
                _fixedInput!.ResetTransientState();
                _accumulator -= _fixedDeltaTime;
                _totalTime += _fixedDeltaTime;
                steps++;
            }

            if (steps == _loopOptions.MaximumFixedStepsPerFrame && _accumulator >= _fixedDeltaTime)
            {
                _accumulator %= _fixedDeltaTime;
            }
        }
        else
        {
            _totalTime += deltaTime;
        }

        float alpha = _fixedDeltaTime > 0.0 ? (float)(_accumulator / _fixedDeltaTime) : 0.0f;
        FrameTime time = new(deltaTime, _totalTime, alpha, _frameCount);
        game.InvokeUpdate(time);
        return time;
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
            _input.ClearHeldState();
            _fixedInput?.Reset();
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

    private static double InputTime() => Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;

    private void DispatchInput(in InputEvent item)
    {
        PointerContactId id = item.Kind == InputEventKind.TouchDown || (item.Kind == InputEventKind.MouseButton && item.IsDown)
            ? new PointerContactId(++_lastContactId) : default;
        _input.Apply(item, id);
        _fixedInput?.Apply(item, id, preserveMotion: true);
    }

    void IPlatformEventSink.OnKeyEvent(KeyCode key, bool isDown, bool isRepeat, double? timestampSeconds)
        => DispatchInput(new InputEvent(InputEventKind.Key, timestampSeconds ?? InputTime(), _input.MousePosition)
        { Key = key, IsDown = isDown, IsRepeat = isDown && isRepeat });

    void IPlatformEventSink.OnTextInput(uint utf32CodePoint, double? timestampSeconds)
        => DispatchInput(new InputEvent(InputEventKind.TextInput, timestampSeconds ?? InputTime(), _input.MousePosition)
        { CodePoint = utf32CodePoint });

    void IPlatformEventSink.OnMouseMove(float x, float y, double? timestampSeconds)
        => DispatchInput(new InputEvent(InputEventKind.MouseMove, timestampSeconds ?? InputTime(), new(x, y)));

    void IPlatformEventSink.OnMouseMoveRelative(float deltaX, float deltaY, double? timestampSeconds)
        => DispatchInput(new InputEvent(InputEventKind.MouseMoveRelative, timestampSeconds ?? InputTime(), _input.MousePosition)
        { Delta = new(deltaX, deltaY) });

    void IPlatformEventSink.OnMouseButton(MouseButton button, bool isDown, double? timestampSeconds)
        => DispatchInput(new InputEvent(InputEventKind.MouseButton, timestampSeconds ?? InputTime(), _input.MousePosition)
        { Button = button, IsDown = isDown });

    void IPlatformEventSink.OnMouseButtonCancel(MouseButton button, double? timestampSeconds)
        => DispatchInput(new InputEvent(InputEventKind.MouseButtonCancel, timestampSeconds ?? InputTime(), _input.MousePosition)
        { Button = button });

    void IPlatformEventSink.OnMouseWheel(float deltaX, float deltaY, double? timestampSeconds)
        => DispatchInput(new InputEvent(InputEventKind.MouseWheel, timestampSeconds ?? InputTime(), _input.MousePosition)
        { Delta = new(deltaX, deltaY) });

    void IPlatformEventSink.OnTouchDown(int id, float x, float y, TouchTool tool, float? pressure, double? timestampSeconds)
        => DispatchInput(new InputEvent(InputEventKind.TouchDown, timestampSeconds ?? InputTime(), new(x, y))
        { TouchId = id, TouchTool = tool, Pressure = pressure });

    void IPlatformEventSink.OnTouchMove(int id, float x, float y, float? pressure, double? timestampSeconds)
        => DispatchInput(new InputEvent(InputEventKind.TouchMove, timestampSeconds ?? InputTime(), new(x, y))
        { TouchId = id, Pressure = pressure });

    void IPlatformEventSink.OnTouchUp(int id, float x, float y, float? pressure, double? timestampSeconds)
        => DispatchInput(new InputEvent(InputEventKind.TouchUp, timestampSeconds ?? InputTime(), new(x, y))
        { TouchId = id, Pressure = pressure });

    void IPlatformEventSink.OnTouchCancel(int id, double? timestampSeconds)
        => DispatchInput(new InputEvent(InputEventKind.TouchCancel, timestampSeconds ?? InputTime(), default)
        { TouchId = id });

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        CheckAccess();
        Shutdown(suppressErrors: false);
    }

    private void Shutdown(bool suppressErrors)
    {
        _disposed = true;
        Exception? failure = null;
        if (_game is not null)
        {
            Game game = _game;
            _game = null;
            using var scope = _synchronizationContext!.Enter();
            Attempt(_sessionCancellation.Cancel);
            Attempt(game.InvokeUnload);
        }
        _synchronizationContext?.Close();
        _sessionCancellation.Dispose();
        Attempt(_graphicsBackend.Dispose);
        if (_window is not null)
        {
            Attempt(_window.Dispose);
            _window = null;
        }
        Attempt(_platformBackend.Dispose);

        if (!suppressErrors && failure is not null)
        {
            ExceptionDispatchInfo.Throw(failure);
        }

        void Attempt(Action cleanup)
        {
            try
            {
                cleanup();
            }
            catch (Exception error)
            {
                failure ??= error;
            }
        }
    }
}
