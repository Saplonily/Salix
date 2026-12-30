using System.Runtime.InteropServices;
using Miniaudio;

namespace Salix.Audio.MiniAudio;

/// <summary>A miniaudio engine for device playback or explicit offline mixing.</summary>
public sealed unsafe class MiniAudioBackend : IAudioBackend
{
    private struct State
    {
        internal ma_engine Engine;
        internal StreamVfs Vfs;
    }

    private State* _state;
    private readonly int _offlineChannels;
    private readonly uint _sampleRate;

    /// <summary>Opens and starts the default playback device.</summary>
    public MiniAudioBackend() : this(0, 0) { }

    private MiniAudioBackend(int sampleRate, int channels)
    {
        _offlineChannels = channels;
        var config = ma.engine_config_init();
        config.noDevice = channels == 0 ? 0u : 1u;
        config.channels = (uint)channels;
        config.sampleRate = (uint)sampleRate;
        _state = (State*)NativeMemory.Alloc((nuint)sizeof(State));
        try
        {
            _state->Vfs = new StreamVfs();
            config.pResourceManagerVFS = &_state->Vfs;
            Check(ma.engine_init(&config, &_state->Engine));
            _sampleRate = ma.engine_get_sample_rate(&_state->Engine);
        }
        catch
        {
            NativeMemory.Free(_state);
            throw;
        }
    }

    /// <summary>Creates a device-free engine whose clock advances only in <see cref="Mix"/>.</summary>
    public static MiniAudioBackend CreateOffline(int sampleRate = 48000, int channels = 1)
    {
        // Stream page sizes use integer samples per millisecond.
        ArgumentOutOfRangeException.ThrowIfLessThan(sampleRate, 1000);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(sampleRate, 384000);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(channels);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(channels, 254); // MA_MAX_CHANNELS
        return new MiniAudioBackend(sampleRate, channels);
    }

    /// <summary>Reads whole interleaved frames from an offline engine. Voice reclamation belongs to the server.</summary>
    public void Mix(Span<float> samples)
    {
        ObjectDisposedException.ThrowIf(_state is null, this);
        if (_offlineChannels == 0)
        {
            throw new InvalidOperationException(SR.OfflineOnly);
        }
        if (samples.Length % _offlineChannels != 0)
        {
            throw new ArgumentException(SR.IncompleteFrame, nameof(samples));
        }
        fixed (float* output = samples)
        {
            Check(ma.engine_read_pcm_frames(&_state->Engine, output, (ulong)(samples.Length / _offlineChannels), null));
        }
    }

    IAudioBusBackend IAudioBackend.CreateBus(IAudioBusBackend? parent)
    {
        ObjectDisposedException.ThrowIf(_state is null, this);
        return new MiniAudioBus(&_state->Engine, (MiniAudioBus?)parent, _sampleRate);
    }

    IAudioClipBackend IAudioBackend.CreateClip(Stream source, AudioLoadMode mode)
    {
        ObjectDisposedException.ThrowIf(_state is null, this);
        return new MiniAudioClip(source, mode, _sampleRate);
    }

    IAudioVoiceBackend IAudioBackend.CreateVoice(IAudioClipBackend clip, IAudioBusBackend bus, AudioPlayOptions options)
    {
        ObjectDisposedException.ThrowIf(_state is null, this);
        return new MiniAudioVoice(&_state->Engine, (MiniAudioBus)bus, options, _sampleRate, ((MiniAudioClip)clip).CreateSource());
    }

    IAudioVoiceBackend IAudioBackend.CreateStreamingVoice(Stream source, IAudioBusBackend bus, AudioPlayOptions options)
    {
        MiniAudioBus group;
        StreamingSource stream;
        try
        {
            ObjectDisposedException.ThrowIf(_state is null, this);
            group = (MiniAudioBus)bus;
            stream = new StreamingSource(&_state->Engine, &_state->Vfs, source, options.Loop);
        }
        catch
        {
            source.Dispose();
            throw;
        }
        return new MiniAudioVoice(&_state->Engine, group, options, _sampleRate, stream);
    }

    public void Dispose()
    {
        if (_state is not null)
        {
            ma.engine_uninit(&_state->Engine);
            NativeMemory.Free(_state);
            _state = null;
        }
    }

    internal static void Check(ma_result result)
    {
        if (result != ma_result.MA_SUCCESS)
        {
            throw new InvalidOperationException(SR.NativeError(result));
        }
    }

    internal static ulong Frames(TimeSpan duration, uint sampleRate)
        => (ulong)Math.Round(duration.TotalSeconds * sampleRate);

    internal static void SetGain(ma_sound* node, float gain, ulong frames, bool fadeIn = false)
    {
        // miniaudio defers one fade per node. Retargeting before the next mix must preserve its pending start gain.
        ref var pending = ref node->engineNode.fadeSettings;
        float start = frames == 0 ? gain : fadeIn ? 0 : -1;
        if (start < 0 && Volatile.Read(ref pending.fadeLengthInFrames.value) != ulong.MaxValue)
        {
            start = Volatile.Read(ref pending.volumeBeg.value);
        }
        ma.sound_set_fade_in_pcm_frames(node, start, gain, frames);
    }
}
