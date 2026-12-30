namespace Salix.Audio;

/// <summary>A mix node. Volume, mute and pause are local; the voice count includes all descendants.</summary>
public sealed class AudioBus : IDisposable
{
    private int _maxVoices;
    private VoiceOverflow _overflow;
    private float _volume = 1;
    private bool _muted;

    internal AudioBus(AudioServer server, AudioBus? parent, IAudioBusBackend backend)
    {
        Server = server;
        Parent = parent;
        Backend = backend;
        _maxVoices = parent is null ? 128 : int.MaxValue;
        parent?.Children.Add(this);
    }

    internal AudioServer Server { get; }
    internal IAudioBusBackend Backend { get; }
    internal List<AudioBus> Children { get; } = [];
    public AudioBus? Parent { get; }
    public bool IsDisposed { get; private set; }
    public int VoiceCount { get; private set; }

    /// <summary>Admission limit. Lowering it does not interrupt existing voices.</summary>
    public int MaxVoices
    {
        get => _maxVoices;
        set
        {
            CheckAlive();
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            _maxVoices = value;
        }
    }

    public VoiceOverflow Overflow
    {
        get => _overflow;
        set
        {
            CheckAlive();
            if (!Enum.IsDefined(value))
            {
                throw new ArgumentOutOfRangeException(nameof(value));
            }
            _overflow = value;
        }
    }

    public float Volume
    {
        get => _volume;
        set => SetVolume(value, TimeSpan.Zero);
    }

    public bool Muted
    {
        get => _muted;
        set
        {
            CheckAlive();
            Backend.SetMuted(value);
            _muted = value;
        }
    }

    public bool IsPaused { get; private set; }
    public bool IsEffectivelyPaused => IsPaused || Parent?.IsEffectivelyPaused == true;

    public void SetVolume(float value, TimeSpan duration)
    {
        CheckAlive();
        AudioPlayOptions.ValidateGain(value);
        ArgumentOutOfRangeException.ThrowIfLessThan(duration, TimeSpan.Zero);
        _volume = value;
        ApplyGain(duration);
    }

    internal void ApplyGain(TimeSpan duration) => Backend.SetVolume(Server.MixGain(this), duration);

    public void Pause() => SetPaused(true);
    public void Resume() => SetPaused(false);

    private void SetPaused(bool paused)
    {
        CheckAlive();
        Backend.SetPaused(paused);
        IsPaused = paused;
    }

    public AudioBus CreateBus()
    {
        CheckAlive();
        return Server.CreateBus(this);
    }

    public AudioVoice Play(AudioClip clip, AudioPlayOptions? options = null)
    {
        CheckAlive();
        return Server.Play(this, clip, options);
    }

    public AudioVoice Play(AudioCue cue, AudioPlayOptions? options = null)
    {
        CheckAlive();
        return Server.Play(this, cue, options);
    }

    public void StopAll()
    {
        CheckAlive();
        Server.StopAll(this);
    }

    internal void AdjustCount(int delta)
    {
        for (var bus = this; bus is not null; bus = bus.Parent)
        {
            bus.VoiceCount += delta;
        }
    }

    internal bool IsWithin(AudioBus ancestor)
    {
        for (var bus = this; bus is not null; bus = bus.Parent)
        {
            if (bus == ancestor)
            {
                return true;
            }
        }
        return false;
    }

    internal void CheckAlive() => ObjectDisposedException.ThrowIf(IsDisposed || Server.IsDisposed, this);

    /// <summary>Stops the subtree and releases its mix nodes. The master belongs to the server.</summary>
    public void Dispose()
    {
        if (IsDisposed)
        {
            return;
        }
        if (Parent is null && !Server.IsDisposed)
        {
            throw new InvalidOperationException(SR.MasterOwnedByServer);
        }
        Server.CheckReentry();
        IsDisposed = true;
        Server.Release(this);
    }
}
