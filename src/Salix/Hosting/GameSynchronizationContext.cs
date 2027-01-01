namespace Salix;

internal sealed class GameSynchronizationContext : SynchronizationContext
{
    private readonly Thread _owner = Thread.CurrentThread;
    private readonly Lock _gate = new();
    private Queue<(SendOrPostCallback Callback, object? State)> _pending = new();
    private Queue<(SendOrPostCallback Callback, object? State)> _ready = new();
    private bool _closed;

    internal bool IsOwnerThread => Thread.CurrentThread == _owner;

    public override SynchronizationContext CreateCopy() => this;

    public override void Post(SendOrPostCallback d, object? state)
    {
        ArgumentNullException.ThrowIfNull(d);
        lock (_gate)
        {
            if (!_closed) _pending.Enqueue((d, state));
        }
    }

    public override void Send(SendOrPostCallback d, object? state)
    {
        ArgumentNullException.ThrowIfNull(d);
        if (!IsOwnerThread) throw new NotSupportedException(SR.CrossThreadSend);
        ObjectDisposedException.ThrowIf(_closed, this);
        using var scope = Enter();
        d(state);
    }

    internal void DispatchPending()
    {
        lock (_gate)
        {
            if (_pending.Count == 0) return;
            // A continuation that repeatedly yields must not prevent the frame from advancing.
            (_pending, _ready) = (_ready, _pending);
        }

        while (_ready.TryDequeue(out var work))
        {
            work.Callback(work.State);
        }
    }

    internal void Close()
    {
        lock (_gate)
        {
            _closed = true;
            _pending.Clear();
        }
        _ready.Clear();
    }

    internal Scope Enter() => new(this);

    internal readonly struct Scope : IDisposable
    {
        private readonly SynchronizationContext? _previous;

        internal Scope(GameSynchronizationContext context)
        {
            _previous = Current;
            SetSynchronizationContext(context);
        }

        public void Dispose() => SetSynchronizationContext(_previous);
    }
}
