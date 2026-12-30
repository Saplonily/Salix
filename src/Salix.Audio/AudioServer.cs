namespace Salix.Audio;

/// <summary>Owns an audio backend, its mix tree and playing voices. Use from one thread.</summary>
public sealed class AudioServer : IDisposable
{
    private static readonly AudioPlayOptions Defaults = new();
    private readonly IAudioBackend _backend;
    private readonly HashSet<AudioClip> _clips = [];
    private readonly HashSet<AudioSnapshot> _snapshots = [];
    private readonly LinkedList<VoiceSlot> _playing = new();
    private readonly Stack<VoiceSlot> _free = new();
    private bool _inStreamOperation;

    public AudioServer(IAudioBackend backend)
    {
        ArgumentNullException.ThrowIfNull(backend);
        _backend = backend;
        try
        {
            Master = new AudioBus(this, null, backend.CreateBus(null));
        }
        catch
        {
            backend.Dispose();
            throw;
        }
    }

    public AudioBus Master { get; }
    public bool IsDisposed { get; private set; }
    public int VoiceCount => _playing.Count;
    public int MaxVoices { get => Master.MaxVoices; set => Master.MaxVoices = value; }
    public VoiceOverflow Overflow { get => Master.Overflow; set => Master.Overflow = value; }

    /// <summary>Decodes a borrowed stream at its current position into resident PCM.</summary>
    public AudioClip CreateDecodedClip(Stream source) => CreateResident(source, AudioLoadMode.Decoded);

    /// <summary>Retains encoded bytes from a borrowed stream and decodes separately per playback.</summary>
    public AudioClip CreateCompressedClip(Stream source) => CreateResident(source, AudioLoadMode.Compressed);

    private AudioClip CreateResident(Stream source, AudioLoadMode mode)
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        ArgumentNullException.ThrowIfNull(source);
        using var operation = new StreamOperation(this);
        AudioClip clip = new(this, mode, _backend.CreateClip(source, mode), null);
        _clips.Add(clip);
        return clip;
    }

    /// <summary>Each invocation transfers a fresh, readable, seekable stream positioned at the audio payload.</summary>
    public AudioClip CreateStreamingClip(Func<Stream> openRead)
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        ArgumentNullException.ThrowIfNull(openRead);
        AudioClip clip = new(this, AudioLoadMode.Streaming, null, openRead);
        _clips.Add(clip);
        return clip;
    }

    public AudioSnapshot CreateSnapshot()
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        AudioSnapshot snapshot = new(this);
        _snapshots.Add(snapshot);
        return snapshot;
    }

    internal AudioBus CreateBus(AudioBus parent) => new(this, parent, _backend.CreateBus(parent.Backend));

    internal float MixGain(AudioBus bus)
    {
        float gain = bus.Volume;
        foreach (var snapshot in _snapshots)
        {
            if (snapshot.IsActive && snapshot.Gains.TryGetValue(bus, out float adjustment))
            {
                gain *= adjustment;
            }
        }
        return gain;
    }

    public AudioVoice Play(AudioClip clip, AudioPlayOptions? options = null) => Master.Play(clip, options);

    public AudioVoice Play(AudioCue cue, AudioPlayOptions? options = null) => Master.Play(cue, options);

    internal AudioVoice Play(AudioBus bus, AudioClip clip, AudioPlayOptions? options)
    {
        ArgumentNullException.ThrowIfNull(clip);
        CheckClip(clip);
        options ??= Defaults;
        options.Validate();
        return Admit(bus, options.Priority, out var victim) ? Start(bus, clip, options, victim) : default;
    }

    internal AudioVoice Play(AudioBus bus, AudioCue cue, AudioPlayOptions? options)
    {
        ArgumentNullException.ThrowIfNull(cue);
        foreach (var clip in cue.Clips) CheckClip(clip);
        options ??= Defaults;
        options.Validate();
        if (!Admit(bus, options.Priority, out var victim)) return default;

        var voice = Start(bus, cue.Pick(), cue.Apply(options), victim);
        cue.Advance();
        return voice;
    }

    private void CheckClip(AudioClip clip)
    {
        ObjectDisposedException.ThrowIf(clip.IsDisposed, clip);
        if (clip.Server != this)
        {
            throw new ArgumentException(SR.DifferentServer, nameof(clip));
        }
    }

    private AudioVoice Start(AudioBus bus, AudioClip clip, AudioPlayOptions options, VoiceSlot? victim)
    {
        using var operation = new StreamOperation(this);
        var backend = clip.Backend is not null
            ? _backend.CreateVoice(clip.Backend, bus.Backend, options)
            : _backend.CreateStreamingVoice(clip.OpenRead(), bus.Backend, options);
        try
        {
            // Do not disturb an existing voice if preparing its replacement failed.
            if (victim is not null)
            {
                Detach(victim).Dispose();
            }
            backend.Start();
        }
        catch
        {
            backend.Dispose();
            throw;
        }
        var slot = _free.TryPop(out var available) ? available : new VoiceSlot();
        slot.Assign(clip, bus, backend, options);
        _playing.AddLast(slot.Node);
        bus.AdjustCount(1);
        return new AudioVoice(slot);
    }

    private bool Admit(AudioBus bus, int priority, out VoiceSlot? victim)
    {
        victim = null;
        AudioBus? full = null;
        bool byPriority = false;
        for (var current = bus; current is not null; current = current.Parent)
        {
            if (current.VoiceCount < current.MaxVoices)
            {
                continue;
            }
            if (current.VoiceCount > current.MaxVoices || current.MaxVoices == 0 || current.Overflow == VoiceOverflow.RejectNew)
            {
                return false;
            }
            full ??= current;
            byPriority |= current.Overflow == VoiceOverflow.StopLowestPriority;
        }
        if (full is null)
        {
            return true;
        }

        // Every ancestor budget is satisfied by a single victim in the innermost full subtree.
        foreach (var slot in _playing)
        {
            if (!slot.Bus.IsWithin(full))
            {
                continue;
            }
            if (!byPriority)
            {
                victim = slot;
                return true;
            }
            if (slot.Priority <= priority && (victim is null || slot.Priority < victim.Priority))
            {
                victim = slot;
            }
        }
        return victim is not null;
    }

    /// <summary>Reclaims completed voices and reports background failures. Does not advance the audio clock.</summary>
    public void Update()
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        using var operation = new StreamOperation(this);
        Cleanup cleanup = new();
        for (var node = _playing.First; node is not null;)
        {
            var slot = node.Value;
            node = node.Next;
            Exception? error = slot.Backend.Error;
            if (error is not null)
            {
                cleanup.Add(error);
            }
            else if (!slot.Backend.IsFinished)
            {
                continue;
            }
            cleanup.Release(Detach(slot));
        }
        cleanup.Finish();
    }

    internal void Stop(VoiceSlot slot)
    {
        using var operation = new StreamOperation(this);
        Detach(slot).Dispose();
    }

    private IAudioVoiceBackend Detach(VoiceSlot slot)
    {
        _playing.Remove(slot.Node);
        slot.Bus.AdjustCount(-1);
        var backend = slot.Clear();
        _free.Push(slot);
        return backend;
    }

    public void StopAll() => Master.StopAll();

    internal void StopAll(AudioBus bus)
    {
        Cleanup cleanup = new();
        StopMatching(bus, null, ref cleanup);
        cleanup.Finish();
    }

    private void StopMatching(AudioBus? bus, AudioClip? clip, ref Cleanup cleanup)
    {
        using var operation = new StreamOperation(this);
        for (var node = _playing.First; node is not null;)
        {
            var slot = node.Value;
            node = node.Next;
            if (slot.Clip == clip || (bus is not null && slot.Bus.IsWithin(bus)))
            {
                cleanup.Release(Detach(slot));
            }
        }
    }

    internal void Release(AudioClip clip)
    {
        _clips.Remove(clip);
        Cleanup cleanup = new();
        StopMatching(null, clip, ref cleanup);
        if (clip.Backend is not null)
        {
            cleanup.Release(clip.Backend);
        }
        cleanup.Finish();
    }

    internal void Release(AudioSnapshot snapshot) => _snapshots.Remove(snapshot);

    internal void Release(AudioBus bus)
    {
        Cleanup cleanup = new();
        StopMatching(bus, null, ref cleanup);
        foreach (var snapshot in _snapshots)
        {
            snapshot.Gains.Remove(bus);
        }
        foreach (var child in bus.Children.ToArray())
        {
            cleanup.Release(child);
        }
        bus.Parent?.Children.Remove(bus);
        cleanup.Release(bus.Backend);
        cleanup.Finish();
    }

    public void Dispose()
    {
        if (IsDisposed)
        {
            return;
        }
        CheckReentry();
        IsDisposed = true;
        Cleanup cleanup = new();
        foreach (var snapshot in _snapshots.ToArray())
        {
            cleanup.Release(snapshot);
        }
        cleanup.Release(Master);
        foreach (var clip in _clips.ToArray())
        {
            cleanup.Release(clip);
        }
        cleanup.Release(_backend);
        cleanup.Finish();
    }

    internal void CheckReentry()
    {
        if (_inStreamOperation)
        {
            throw new InvalidOperationException(SR.StreamReentry);
        }
    }

    // A user stream may call back into the server while a native object is being constructed or released.
    private readonly ref struct StreamOperation
    {
        private readonly AudioServer _server;

        internal StreamOperation(AudioServer server)
        {
            server.CheckReentry();
            _server = server;
            server._inStreamOperation = true;
        }

        public void Dispose() => _server._inStreamOperation = false;
    }

    private struct Cleanup
    {
        private List<Exception>? _errors;

        internal void Add(Exception error) => (_errors ??= []).Add(error);

        internal void Release(IDisposable resource)
        {
            try
            {
                resource.Dispose();
            }
            catch (Exception error)
            {
                Add(error);
            }
        }

        internal readonly void Finish()
        {
            if (_errors is not null)
            {
                throw new AggregateException(_errors);
            }
        }
    }
}
