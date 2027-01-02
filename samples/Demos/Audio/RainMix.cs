using Salix.Audio;
using Salix.Resource;

namespace Salix.Sample.Audio;

internal sealed class RainMix
{
    private readonly AudioCue _drops;
    private readonly AudioCue _steps;

    internal AudioBus Weather { get; }
    internal AudioBus Drops { get; }
    internal AudioBus Steps { get; }
    internal AudioSnapshot Indoors { get; }
    internal AudioVoice LastDrop { get; private set; }
    internal AudioVoice LastStep { get; private set; }

    internal RainMix(AudioServer audio, ContentManager<string> content)
    {
        audio.Master.Volume = 0.6f;
        Weather = audio.Master.CreateBus();
        Weather.Volume = 0.7f;
        Drops = Weather.CreateBus();
        Drops.MaxVoices = 3;
        Drops.Overflow = VoiceOverflow.StopOldest;
        Steps = audio.Master.CreateBus();
        Steps.MaxVoices = 2;
        Steps.Overflow = VoiceOverflow.StopOldest;
        Indoors = audio.CreateSnapshot().SetGain(Weather, 0.25f).SetGain(Drops, 0.5f);

        _drops = new AudioCue
        {
            Clips = [content.Load<AudioClip>("drops/1"), content.Load<AudioClip>("drops/2"), content.Load<AudioClip>("drops/3")],
            Selection = AudioSelection.Random,
            PitchRange = (0.8f, 1.25f),
            VolumeRange = (0.6f, 1)
        };
        _steps = new AudioCue
        {
            Clips = [content.Load<AudioClip>("steps/1"), content.Load<AudioClip>("steps/2"), content.Load<AudioClip>("steps/3")],
            Selection = AudioSelection.Shuffle,
            PitchRange = (0.92f, 1.08f),
            VolumeRange = (0.8f, 1)
        };
        Weather.Play(content.Load<AudioClip>("rain"), new() { Loop = true, FadeIn = TimeSpan.FromSeconds(1) });
    }

    internal void Drop(float pan) => LastDrop = Drops.Play(_drops, new() { Pan = pan });

    internal void Step(float pan) => LastStep = Steps.Play(_steps, new() { Pan = pan });

    internal void ToggleIndoors()
    {
        if (Indoors.IsActive) Indoors.Deactivate(TimeSpan.FromMilliseconds(600));
        else Indoors.Activate(TimeSpan.FromMilliseconds(350));
    }
}
