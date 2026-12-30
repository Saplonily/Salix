namespace Salix.Audio.Dummy;

/// <summary>A silent engine with an explicit clock and a fixed simulated length for every clip. Does not decode audio.</summary>
public sealed class DummyAudioBackend : IAudioBackend
{
    private readonly HashSet<Voice> _voices = [];
    private readonly TimeSpan _clipLength;
    private bool _disposed;

    public DummyAudioBackend() : this(TimeSpan.FromSeconds(1)) { }

    public DummyAudioBackend(TimeSpan clipLength)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(clipLength, TimeSpan.Zero);
        _clipLength = clipLength;
    }

    public void Advance(TimeSpan elapsed)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentOutOfRangeException.ThrowIfLessThan(elapsed, TimeSpan.Zero);
        foreach (var voice in _voices)
        {
            voice.Advance(elapsed);
        }
    }

    IAudioBusBackend IAudioBackend.CreateBus(IAudioBusBackend? parent)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        return new Bus((Bus?)parent);
    }

    IAudioClipBackend IAudioBackend.CreateClip(Stream source, AudioLoadMode mode) => new Clip();

    IAudioVoiceBackend IAudioBackend.CreateVoice(IAudioClipBackend clip, IAudioBusBackend bus, AudioPlayOptions options)
        => new Voice(this, (Bus)bus, options, null);

    IAudioVoiceBackend IAudioBackend.CreateStreamingVoice(Stream source, IAudioBusBackend bus, AudioPlayOptions options)
        => new Voice(this, (Bus)bus, options, source);

    public void Dispose() => _disposed = true;

    private sealed class Clip : IAudioClipBackend
    {
        public void Dispose() { }
    }

    private sealed class Bus : IAudioBusBackend
    {
        private readonly Bus? _parent;
        private bool _paused;

        internal Bus(Bus? parent) => _parent = parent;
        internal bool Paused => _paused || _parent?.Paused == true;
        public void SetPaused(bool paused) => _paused = paused;
        public void SetMuted(bool muted) { }
        public void SetVolume(float gain, TimeSpan duration) { }
        public void Dispose() { }
    }

    private sealed class Voice : IAudioVoiceBackend
    {
        private readonly DummyAudioBackend _owner;
        private readonly Bus _bus;
        private readonly Stream? _stream;
        private bool _paused;
        private TimeSpan? _remaining;
        private double _position;

        internal Voice(DummyAudioBackend owner, Bus bus, AudioPlayOptions options, Stream? stream)
        {
            _owner = owner;
            _bus = bus;
            _stream = stream;
            Loop = options.Loop;
            Pitch = options.Pitch;
        }

        public Exception? Error => null;
        public bool IsFinished { get; private set; }
        public bool Loop { private get; set; }
        public float Pitch { private get; set; }
        public float Pan { set { } }
        public TimeSpan Position
        {
            get => TimeSpan.FromTicks((long)_position);
            set => _position = value.Ticks;
        }

        public void Start() => _owner._voices.Add(this);
        public void SetPaused(bool paused) => _paused = paused;
        public void SetVolume(float gain, TimeSpan duration) { }
        public void Stop(TimeSpan fadeOut) => _remaining = fadeOut;

        internal void Advance(TimeSpan elapsed)
        {
            if (IsFinished || _paused || _bus.Paused)
            {
                return;
            }
            if (_remaining.HasValue)
            {
                if (elapsed >= _remaining.Value)
                {
                    elapsed = _remaining.Value;
                    IsFinished = true;
                }
                _remaining -= elapsed;
            }
            _position += elapsed.Ticks * (double)Pitch;
            long length = _owner._clipLength.Ticks;
            if (_position >= length)
            {
                _position = Loop ? _position % length : length;
                IsFinished |= !Loop;
            }
        }

        public void Dispose()
        {
            _owner._voices.Remove(this);
            _stream?.Dispose();
        }
    }
}
