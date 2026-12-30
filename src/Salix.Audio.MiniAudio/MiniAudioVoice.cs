using System.Runtime.InteropServices;
using Miniaudio;
using static Miniaudio.ma_sound_flags;
using static Salix.Audio.MiniAudio.MiniAudioBackend;

namespace Salix.Audio.MiniAudio;

internal unsafe interface IVoiceSource : IDisposable
{
    void* Pointer { get; }
    Exception? Error => null;
}

internal sealed unsafe class MiniAudioVoice : IAudioVoiceBackend
{
    private readonly IVoiceSource _source;
    private readonly uint _sampleRate;
    private ma_sound* _sound;
    private bool _stopping;

    internal MiniAudioVoice(ma_engine* engine, MiniAudioBus bus, AudioPlayOptions options, uint sampleRate, IVoiceSource source)
    {
        _source = source;
        _sampleRate = sampleRate;
        bool attached = false;
        try
        {
            _sound = (ma_sound*)NativeMemory.Alloc((nuint)sizeof(ma_sound));
            var flags = MA_SOUND_FLAG_NO_SPATIALIZATION | MA_SOUND_FLAG_NO_PITCH;
            if (options.Loop)
            {
                flags |= MA_SOUND_FLAG_LOOPING;
            }
            Check(ma.sound_init_from_data_source(engine, source.Pointer, (uint)flags, bus.Group, _sound));
            attached = true;
            Pitch = options.Pitch;
            Pan = options.Pan;
            SetGain(_sound, options.Volume, Frames(options.FadeIn, _sampleRate), fadeIn: true);
        }
        catch
        {
            if (attached)
            {
                ma.sound_uninit(_sound);
            }
            NativeMemory.Free(_sound);
            source.Dispose();
            throw;
        }
    }

    public Exception? Error => _source.Error;

    public bool IsFinished => ma.sound_at_end(_sound) != 0 || (_stopping && ma.sound_get_current_fade_volume(_sound) == 0);

    public TimeSpan Position
    {
        get
        {
            ulong cursor;
            Check(ma.sound_get_cursor_in_pcm_frames(_sound, &cursor));
            return TimeSpan.FromSeconds((double)cursor / _sampleRate);
        }
        set => Check(ma.sound_seek_to_pcm_frame(_sound, Frames(value, _sampleRate)));
    }

    public bool Loop { set => ma.sound_set_looping(_sound, value ? 1u : 0u); }

    public float Pitch
    {
        set
        {
            // The linear resampler delays even unity pitch by a frame. Enable it on first use and keep its history thereafter.
            if (value != 1)
            {
                Volatile.Write(ref _sound->engineNode.isPitchDisabled, 0u);
            }
            ma.sound_set_pitch(_sound, value);
        }
    }

    public float Pan { set => ma.sound_set_pan(_sound, value); }

    public void Start() => Check(ma.sound_start(_sound));

    public void SetPaused(bool paused)
        => Check(ma.node_set_state(_sound, paused ? ma_node_state.ma_node_state_stopped : ma_node_state.ma_node_state_started));

    public void SetVolume(float gain, TimeSpan duration)
        => SetGain(_sound, gain, Frames(duration, _sampleRate));

    public void Stop(TimeSpan fadeOut)
    {
        // Native absolute stop times can drop the last mixing block and continue to elapse under a paused parent.
        SetVolume(0, fadeOut);
        _stopping = true;
    }

    public void Dispose()
    {
        if (_sound is not null)
        {
            ma.sound_uninit(_sound);
            NativeMemory.Free(_sound);
            _sound = null;
            _source.Dispose();
        }
    }
}
