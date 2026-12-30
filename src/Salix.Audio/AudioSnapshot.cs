namespace Salix.Audio;

/// <summary>Applies temporary multiplicative gains without changing bus volume settings.</summary>
public sealed class AudioSnapshot : IDisposable
{
    private readonly AudioServer _server;

    internal AudioSnapshot(AudioServer server) => _server = server;

    internal Dictionary<AudioBus, float> Gains { get; } = [];
    public bool IsActive { get; private set; }
    public bool IsDisposed { get; private set; }

    public AudioSnapshot SetGain(AudioBus bus, float gain)
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        ArgumentNullException.ThrowIfNull(bus);
        bus.CheckAlive();
        if (bus.Server != _server)
        {
            throw new ArgumentException(SR.DifferentServer, nameof(bus));
        }
        AudioPlayOptions.ValidateGain(gain);
        Gains[bus] = gain;
        if (IsActive)
        {
            bus.ApplyGain(TimeSpan.Zero);
        }
        return this;
    }

    public void Activate(TimeSpan duration = default) => SetActive(true, duration);
    public void Deactivate(TimeSpan duration = default) => SetActive(false, duration);

    private void SetActive(bool active, TimeSpan duration)
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        ArgumentOutOfRangeException.ThrowIfLessThan(duration, TimeSpan.Zero);
        if (active == IsActive)
        {
            return;
        }
        IsActive = active;
        foreach (var bus in Gains.Keys)
        {
            bus.ApplyGain(duration);
        }
    }

    public void Dispose()
    {
        if (IsDisposed)
        {
            return;
        }
        if (!_server.IsDisposed)
        {
            Deactivate();
        }
        IsActive = false;
        IsDisposed = true;
        _server.Release(this);
        Gains.Clear();
    }
}
