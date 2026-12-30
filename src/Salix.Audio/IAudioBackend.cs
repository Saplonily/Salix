namespace Salix.Audio;

/// <summary>Audio engine owned by a single server. All calls are serialized on the owner thread.</summary>
public interface IAudioBackend : IDisposable
{
    IAudioBusBackend CreateBus(IAudioBusBackend? parent);

    /// <summary>Consumes encoded bytes at the current position without taking ownership. Mode is Decoded or Compressed.</summary>
    IAudioClipBackend CreateClip(Stream source, AudioLoadMode mode);

    /// <summary>Prepares a stopped voice with an independent cursor.</summary>
    IAudioVoiceBackend CreateVoice(IAudioClipBackend clip, IAudioBusBackend bus, AudioPlayOptions options);

    /// <summary>Takes ownership even on failure. The current position is the payload origin. Disposal drains all reads.</summary>
    IAudioVoiceBackend CreateStreamingVoice(Stream source, IAudioBusBackend bus, AudioPlayOptions options);
}

public interface IAudioClipBackend : IDisposable { }

public interface IAudioBusBackend : IDisposable
{
    void SetVolume(float gain, TimeSpan duration);
    void SetMuted(bool muted);
    void SetPaused(bool paused);
}

public interface IAudioVoiceBackend : IDisposable
{
    /// <summary>True at natural end or after a scheduled stop, but not while paused.</summary>
    bool IsFinished { get; }
    Exception? Error { get; }
    TimeSpan Position { get; set; }
    bool Loop { set; }
    float Pitch { set; }
    float Pan { set; }
    void Start();
    void SetPaused(bool paused);
    void SetVolume(float gain, TimeSpan duration);
    void Stop(TimeSpan fadeOut);
}
