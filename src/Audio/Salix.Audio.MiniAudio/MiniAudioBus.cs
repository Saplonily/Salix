using System.Runtime.InteropServices;
using Miniaudio;
using static Miniaudio.ma_sound_flags;
using static Salix.Audio.MiniAudio.MiniAudioBackend;

namespace Salix.Audio.MiniAudio;

internal sealed unsafe class MiniAudioBus : IAudioBusBackend
{
    private readonly uint _sampleRate;
    private ma_sound* _group;

    internal MiniAudioBus(ma_engine* engine, MiniAudioBus? parent, uint sampleRate)
    {
        _sampleRate = sampleRate;
        _group = (ma_sound*)NativeMemory.Alloc((nuint)sizeof(ma_sound));
        try
        {
            const uint flags = (uint)(MA_SOUND_FLAG_NO_SPATIALIZATION | MA_SOUND_FLAG_NO_PITCH);
            Check(ma.sound_group_init(engine, flags, parent is null ? null : parent.Group, _group));
        }
        catch
        {
            NativeMemory.Free(_group);
            throw;
        }
    }

    internal ma_sound* Group => _group;

    public void SetVolume(float gain, TimeSpan duration)
        => SetGain(_group, gain, Frames(duration, _sampleRate));

    public void SetMuted(bool muted) => ma.sound_group_set_volume(_group, muted ? 0 : 1);

    public void SetPaused(bool paused)
        => Check(paused ? ma.sound_group_stop(_group) : ma.sound_group_start(_group));

    public void Dispose()
    {
        if (_group is not null)
        {
            ma.sound_group_uninit(_group);
            NativeMemory.Free(_group);
            _group = null;
        }
    }
}
