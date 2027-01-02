namespace Salix.Audio;

internal sealed class VoiceSlot
{
    internal VoiceSlot() => Node = new(this);

    internal LinkedListNode<VoiceSlot> Node { get; }
    internal ulong Generation { get; private set; }
    internal AudioClip Clip { get; private set; } = null!;
    internal AudioBus Bus { get; private set; } = null!;
    internal IAudioVoiceBackend Backend { get; private set; } = null!;
    internal int Priority { get; private set; }
    internal float Volume;
    internal float Pitch;
    internal float Pan;
    internal bool Loop;
    internal bool Paused;
    internal bool Stopping;

    internal void Assign(AudioClip clip, AudioBus bus, IAudioVoiceBackend backend, AudioPlayOptions options)
    {
        Clip = clip;
        Bus = bus;
        Backend = backend;
        Priority = options.Priority;
        Volume = options.Volume;
        Pitch = options.Pitch;
        Pan = options.Pan;
        Loop = options.Loop;
        Paused = false;
        Stopping = false;
    }

    internal IAudioVoiceBackend Clear()
    {
        var backend = Backend;
        Generation++;
        Clip = null!;
        Bus = null!;
        Backend = null!;
        return backend;
    }
}
