using System.Buffers;
using System.Drawing;
using System.Runtime.ExceptionServices;
using Android.Content;
using Android.OS;
using Android.Views;

namespace Salix.Android;

/// <summary>
/// Hosts a game in a SurfaceView. Construct, drive and dispose the host on the UI thread.
/// The game factory and configuration delegate execute on the game thread for each new session.
/// </summary>
public sealed class AndroidGameHost : IDisposable
{
    private readonly HandlerThread _thread;
    private readonly Handler _handler;
    private readonly Handler _ui;
    private readonly AndroidGameLoop _loop;
    private readonly GameSurfaceView _view;
    private IBackNavigation? _backTarget;
    private bool _disposed;

    public AndroidGameHost(Context context, Func<Game> createGame, Action<SalixApplicationBuilder>? configure = null)
    {
        RequireUiThread();
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(createGame);
        _ui = new Handler(Looper.MainLooper!);
        _loop = new AndroidGameLoop(createGame, configure, OnStopped, OnBackTargetChanged);
        _view = new GameSurfaceView(context, this);
        _thread = new HandlerThread("Salix.Game");
        _thread.Start();
        _handler = new Handler(_thread.Looper!);
    }

    /// <summary>Insert this view into the activity's layout. The host manages its surface callbacks.</summary>
    public SurfaceView View => _view;

    /// <summary>Raised on the UI thread after the game requests exit and its session has been released.</summary>
    public event EventHandler? Exited;

    /// <summary>Whether the game currently wants the host to intercept system back navigation.</summary>
    public bool CanHandleBack => _backTarget is not null;

    /// <summary>Raised on the UI thread when the host should register or unregister its back callback.</summary>
    public event EventHandler? CanHandleBackChanged;

    /// <summary>Queues a committed back action. Returns false if the host should leave it to the system.</summary>
    public bool TryHandleBack()
    {
        RequireUiThread();
        IBackNavigation? target = _backTarget;
        if (target is null) return false;
        Post(() => _loop.HandleBack(target));
        return true;
    }

    private void OnBackTargetChanged(IBackNavigation? target) => _ui.Post(() =>
    {
        if (!_disposed) SetBackTarget(target);
    });

    private void SetBackTarget(IBackNavigation? target)
    {
        bool wasEnabled = CanHandleBack;
        _backTarget = target;
        if (CanHandleBack != wasEnabled) CanHandleBackChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Resume() => Post(_loop.Resume);
    public void Pause() => Post(_loop.Pause);
    public void RequestExit() => Post(_loop.RequestExit);

    internal void SurfaceChanged(Surface surface, int width, int height, float density, Rectangle safeArea)
        => Post(() => _loop.SurfaceChanged(surface, width, height, density, safeArea));

    internal void SetSafeArea(Rectangle safeArea) => Post(() => _loop.SetSafeArea(safeArea));

    internal void SurfaceDestroyed() => InvokeAndWait(_loop.SurfaceDestroyed);

    internal void SetFocus(bool focused) => Post(() => _loop.SetFocus(focused));

    internal void Key(KeyCode key, bool down, bool repeat, int unicodeChar, double? timestamp)
        => Post(() => _loop.Key(key, down, repeat, unicodeChar, timestamp));

    internal void Touch(TouchSample[] samples, int count)
    {
        Post(() =>
        {
            try { _loop.Touch(samples.AsSpan(0, count)); }
            finally { ArrayPool<TouchSample>.Shared.Return(samples); }
        });
    }

    private void OnStopped(Exception? error)
    {
        _ui.Post(() =>
        {
            if (error is not null) ExceptionDispatchInfo.Throw(error);
            if (!_disposed) Exited?.Invoke(this, EventArgs.Empty);
        });
    }

    private void Post(Action action)
    {
        RequireUiThread();
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!_handler.Post(() => _loop.Dispatch(action))) throw new InvalidOperationException(SR.GameThreadStopped);
    }

    private void InvokeAndWait(Action action)
    {
        // SurfaceDestroyed must not return while EGL can still access the borrowed native window.
        TaskCompletionSource completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
        if (!_handler.Post(() =>
        {
            try
            {
                _loop.Dispatch(action);
                completion.SetResult();
            }
            catch (Exception error)
            {
                completion.SetException(error);
            }
        })) throw new InvalidOperationException(SR.GameThreadStopped);
        completion.Task.GetAwaiter().GetResult();
    }

    public void Dispose()
    {
        RequireUiThread();
        if (_disposed) return;
        _disposed = true;
        _view.Disconnect();
        try
        {
            InvokeAndWait(_loop.Shutdown);
        }
        finally
        {
            _thread.QuitSafely();
            _thread.Join();
            _loop.Dispose();
            _handler.Dispose();
            _thread.Dispose();
            _ui.Dispose();
            SetBackTarget(null);
        }
    }

    private static void RequireUiThread()
    {
        if (!Looper.MainLooper!.IsCurrentThread) throw new InvalidOperationException(SR.UiThreadRequired);
    }
}
