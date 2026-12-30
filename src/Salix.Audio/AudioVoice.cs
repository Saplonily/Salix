namespace Salix.Audio;

/// <summary>A non-owning playback handle. A rejected play returns the default, invalid handle.</summary>
public readonly struct AudioVoice
{
    private readonly VoiceSlot? _slot;
    private readonly ulong _generation;

    internal AudioVoice(VoiceSlot slot)
    {
        _slot = slot;
        _generation = slot.Generation;
    }

    /// <summary>False after immediate stop, replacement, unloading, or reclamation by Update.</summary>
    public bool IsValid => _slot is not null && _slot.Generation == _generation;
    public bool IsPaused => IsValid && (_slot!.Paused || _slot.Bus.IsEffectivelyPaused);
    public bool IsPlaying => IsValid && !IsPaused && !_slot!.Backend.IsFinished;
    public bool IsStopping => IsValid && _slot!.Stopping;

    private VoiceSlot Current => IsValid ? _slot! : throw new ObjectDisposedException(nameof(AudioVoice));

    public float Volume
    {
        get => Current.Volume;
        set => SetVolume(value, TimeSpan.Zero);
    }

    public float Pitch
    {
        get => Current.Pitch;
        set
        {
            var slot = Current;
            AudioPlayOptions.ValidatePitch(value);
            slot.Backend.Pitch = value;
            slot.Pitch = value;
        }
    }

    public float Pan
    {
        get => Current.Pan;
        set
        {
            var slot = Current;
            AudioPlayOptions.ValidatePan(value);
            slot.Backend.Pan = value;
            slot.Pan = value;
        }
    }

    /// <summary>Repeats the entire clip. Streaming changes affect future decoding, not already buffered frames.</summary>
    public bool Loop
    {
        get => Current.Loop;
        set
        {
            var slot = Current;
            slot.Backend.Loop = value;
            slot.Loop = value;
        }
    }

    public TimeSpan Position
    {
        get => Current.Backend.Position;
        set
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, TimeSpan.Zero);
            Current.Backend.Position = value;
        }
    }

    public void SetVolume(float value, TimeSpan duration)
    {
        var slot = Current;
        AudioPlayOptions.ValidateGain(value);
        ArgumentOutOfRangeException.ThrowIfLessThan(duration, TimeSpan.Zero);
        if (!slot.Stopping)
        {
            slot.Backend.SetVolume(value, duration);
            slot.Volume = value;
        }
    }

    public void Pause() => SetPaused(true);
    public void Resume() => SetPaused(false);

    private void SetPaused(bool paused)
    {
        var slot = Current;
        if (slot.Paused != paused)
        {
            slot.Backend.SetPaused(paused);
            slot.Paused = paused;
        }
    }

    /// <summary>Stops immediately or schedules a terminal fade. Safe on a stale handle.</summary>
    public void Stop(TimeSpan fadeOut = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(fadeOut, TimeSpan.Zero);
        if (!IsValid)
        {
            return;
        }
        var slot = _slot!;
        if (fadeOut == TimeSpan.Zero || IsPaused)
        {
            slot.Bus.Server.Stop(slot);
        }
        else if (!slot.Stopping)
        {
            slot.Backend.Stop(fadeOut);
            slot.Stopping = true;
        }
    }
}
