namespace Salix.Tests.Audio;

using System.Runtime.InteropServices;
using Salix.Audio;
using Salix.Audio.MiniAudio;
using Salix.IO;
using Salix.Resource;

[TestClass]
public sealed class StreamingTests
{
    private const int SampleRate = 48000;
    private MiniAudioBackend _engine = null!;
    private AudioServer _audio = null!;

    [TestInitialize]
    public void CreateEngine()
    {
        if (!(OperatingSystem.IsWindows() || OperatingSystem.IsLinux()) ||
            RuntimeInformation.ProcessArchitecture is not (Architecture.X64 or Architecture.Arm64))
        {
            Assert.Inconclusive("Native audio tests require Windows or Linux x64/arm64.");
        }
        _engine = MiniAudioBackend.CreateOffline(SampleRate, 1);
        _audio = new AudioServer(_engine);
    }

    [TestCleanup]
    public void ReleaseEngine() => _audio?.Dispose();

    [TestMethod]
    [DataRow(AudioLoadMode.Decoded)]
    [DataRow(AudioLoadMode.Compressed)]
    [DataRow(AudioLoadMode.Streaming)]
    public void CachedClipMixesIndependentVoicesAndUnloadsDuringPlayback(AudioLoadMode mode)
    {
        MemoryBlobSource<string> memory = new();
        memory.Add("sfx/test.audio", Package(mode, 4096));
        memory.Add("sfx/other.audio", Package(mode, 256));
        using var content = CreateContent(memory);
        var clip = content.Load<AudioClip>("sfx/test");
        Assert.AreEqual(mode, clip.LoadMode);
        var first = _audio.Play(clip);
        AssertMix(0.125f);
        var second = _audio.Play(content.Load<AudioClip>("sfx/test"));
        AssertMix(0.375f);
        first.Stop();
        AssertMix(0.25f);

        _audio.Play(content.Load<AudioClip>("sfx/other"), new() { Loop = true });
        content.Unload("sfx/test");
        Assert.IsFalse(second.IsValid);
        Assert.Throws<ObjectDisposedException>(() => _audio.Play(clip));
        AssertMix(0.125f);
        _audio.Play(content.Load<AudioClip>("sfx/test"));
        AssertMix(0.25f);
    }

    [TestMethod]
    [DataRow(AudioLoadMode.Decoded)]
    [DataRow(AudioLoadMode.Compressed)]
    [DataRow(AudioLoadMode.Streaming)]
    public void EmptyPackagePayloadIsNotCached(AudioLoadMode mode)
    {
        MemoryBlobSource<string> memory = new();
        memory.Add("empty.audio", new byte[] { 83, 76, 65, 85, 1, (byte)mode, 1, 0 });
        using var content = CreateContent(memory);
        Assert.Throws<InvalidDataException>(() => content.Load<AudioClip>("empty"));
        Assert.IsFalse(content.TryGetLoaded<AudioClip>("empty", out _));
    }

    [TestMethod]
    [DataRow(AudioLoadMode.Decoded)]
    [DataRow(AudioLoadMode.Compressed)]
    public void ResidentLoopChangesAffectTheNextBoundary(AudioLoadMode mode)
    {
        MemoryBlobSource<string> memory = new();
        memory.Add("clip.audio", Package(mode, 512));
        using var content = CreateContent(memory);
        var voice = _audio.Play(content.Load<AudioClip>("clip"));
        AssertMix(0.125f);
        voice.Loop = true;
        AssertMix(0.25f);
        AssertMix(0.125f);
        voice.Loop = false;
        AssertMix(0.25f);
        AssertMix(0);
        _audio.Update();
        Assert.IsFalse(voice.IsValid);
    }

    [TestMethod]
    public void StreamingLoopChangesTakeEffectAsBufferedPagesDrain()
    {
        using var clip = _audio.CreateStreamingClip(() => new MemoryStream(Wave(512)));
        var voice = _audio.Play(clip);
        AssertMix(0.125f);
        voice.Loop = true;
        AssertMix(0.25f);
        float[] samples = new float[256];
        Assert.IsTrue(SpinWait.SpinUntil(() =>
        {
            _engine.Mix(samples);
            _audio.Update();
            return samples[0] == 0.125f || !voice.IsValid;
        }, TimeSpan.FromSeconds(5)));
        Assert.IsTrue(voice.IsPlaying);
        voice.Loop = false;
        float[] block = new float[SampleRate / 2];
        Assert.IsTrue(SpinWait.SpinUntil(() =>
        {
            _engine.Mix(block);
            _audio.Update();
            return !voice.IsValid;
        }, TimeSpan.FromSeconds(5)));
    }

    [TestMethod]
    public void FileLoopsUntilUnloadedAndReleasesTheFile()
    {
        var root = Directory.CreateTempSubdirectory();
        try
        {
            string path = Path.Combine(root.FullName, "test.audio");
            File.WriteAllBytes(path, Package(AudioLoadMode.Streaming, 512));
            using var content = CreateContent(new FileSystemBlobSource(root.FullName));
            var clip = content.Load<AudioClip>("test");
            _audio.Play(clip, new() { Loop = true });
            _audio.Play(clip, new() { Loop = true });
            AssertMix(0.25f);
            AssertMix(0.5f);
            AssertMix(0.25f);
            content.UnloadAll();
            AssertMix(0);
            using var exclusive = File.Open(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }

    [TestMethod]
    public void WorkerStreamsFromPayloadOffsetAndSeeksBeyondTheInitialBuffer()
    {
        byte[] payload = Wave(8 * SampleRate);
        ProbeStream stream = new([0, 1, 2, 3, .. payload]) { Position = 4 };
        int owner = Environment.CurrentManagedThreadId;
        int opener = 0;
        using var clip = _audio.CreateStreamingClip(() =>
        {
            opener = Environment.CurrentManagedThreadId;
            return stream;
        });
        var voice = _audio.Play(clip);
        Assert.AreEqual(owner, opener);
        Assert.AreNotEqual(owner, stream.Reader);
        Assert.IsLessThan(payload.Length, stream.BytesRead);
        AssertMix(0.125f);

        voice.Position = TimeSpan.FromSeconds(4);
        float[] samples = new float[256];
        Assert.IsTrue(SpinWait.SpinUntil(() =>
        {
            _engine.Mix(samples);
            _audio.Update();
            return samples[0] != 0;
        }, TimeSpan.FromSeconds(5)));
        Assert.AreEqual(-0.25f, samples[0], 0.0001f);
        AssertMix(-0.25f);
        voice.Stop();
        Assert.AreEqual(1, stream.CloseCount);
    }

    [TestMethod]
    public void UnloadDrainsAnInFlightPageReadBeforeClosingTheStream()
    {
        using ManualResetEventSlim reading = new();
        using ManualResetEventSlim unloading = new();
        ProbeStream stream = new(Wave(8 * SampleRate));
        using ContentManager<string> content = new(config => config.AddLoader(
            _ => _audio.CreateStreamingClip(() => stream),
            clip =>
            {
                unloading.Set();
                clip.Dispose();
            }));
        var voice = _audio.Play(content.Load<AudioClip>("test"));
        bool readDuringUnload = false;
        stream.BeforeRead = () =>
        {
            reading.Set();
            readDuringUnload = unloading.Wait(TimeSpan.FromSeconds(5)) && stream.CanRead;
        };

        _engine.Mix(new float[SampleRate + 256]);
        Assert.IsTrue(reading.Wait(TimeSpan.FromSeconds(5)));
        content.Unload("test");
        Assert.IsTrue(readDuringUnload);
        Assert.IsFalse(voice.IsValid);
        Assert.AreEqual(1, stream.CloseCount);
    }

    [TestMethod]
    public void CompletedStreamIsClosedWithoutUnloadingTheClip()
    {
        ProbeStream stream = new(Wave(256));
        using var clip = _audio.CreateStreamingClip(() => stream);
        var voice = _audio.Play(clip);
        AssertMix(0.125f);
        AssertMix(0);
        Assert.IsTrue(voice.IsValid);
        _audio.Update();
        Assert.IsFalse(voice.IsValid);
        Assert.AreEqual(1, stream.CloseCount);
    }

    [TestMethod]
    public void ReadFailureAfterStartupStopsOnlyTheFaultedVoice()
    {
        ProbeStream stream = new(Wave(8 * SampleRate));
        using var clip = _audio.CreateStreamingClip(() => stream);
        using var other = _audio.CreateStreamingClip(() => new MemoryStream(Wave(256)));
        var faulty = _audio.Play(clip);
        var healthy = _audio.Play(other, new() { Loop = true });
        IOException failure = new();
        stream.BeforeRead = () => throw failure;
        faulty.Position = TimeSpan.FromSeconds(4);
        float[] samples = new float[256];
        var error = Assert.Throws<AggregateException>(() => SpinWait.SpinUntil(() =>
        {
            _engine.Mix(samples);
            _audio.Update();
            return !faulty.IsValid;
        }, TimeSpan.FromSeconds(5)));
        Assert.AreSame(failure, error.InnerException?.InnerException);
        Assert.IsFalse(faulty.IsValid);
        Assert.AreEqual(1, stream.CloseCount);
        Assert.IsTrue(healthy.IsValid);
        AssertMix(0.125f);
    }

    [TestMethod]
    public void FailedOpensAndWorkerErrorsReleaseStreamsAndAllowRetry()
    {
        byte[] bytes = Wave(512);
        ProbeStream unsupported = new(bytes) { Seekable = false };
        ProbeStream corrupt = new([1, 2, 3, 4]);
        IOException failure = new();
        ProbeStream broken = new(bytes) { BeforeRead = () => throw failure };
        ProbeStream good = new(bytes);
        Queue<Stream> attempts = new([unsupported, corrupt, broken, good]);
        using var clip = _audio.CreateStreamingClip(attempts.Dequeue);

        Assert.Throws<NotSupportedException>(() => _audio.Play(clip));
        Assert.AreEqual(0, unsupported.BytesRead);
        Assert.AreEqual(1, unsupported.CloseCount);
        Assert.Throws<InvalidOperationException>(() => _audio.Play(clip));
        Assert.AreEqual(1, corrupt.CloseCount);
        var error = Assert.Throws<IOException>(() => _audio.Play(clip));
        Assert.AreSame(failure, error.InnerException);
        Assert.AreEqual(1, broken.CloseCount);
        _audio.Play(clip);
        AssertMix(0.125f);
    }

    [TestMethod]
    public void NestedMixUsesMultiplicativeSnapshotsWithoutChangingUserVolume()
    {
        using var clip = _audio.CreateDecodedClip(new MemoryStream(Wave(256)));
        using var group = _audio.Master.CreateBus();
        var child = group.CreateBus();
        group.Volume = 0.5f;
        child.Volume = 0.5f;
        var voice = child.Play(clip, new() { Loop = true });
        using var first = _audio.CreateSnapshot().SetGain(group, 0.5f);
        using var second = _audio.CreateSnapshot().SetGain(group, 0.25f);
        AssertMix(0.03125f);
        first.Activate();
        second.Activate();
        AssertMix(0.00390625f);
        group.Muted = true;
        AssertMix(0);
        first.Deactivate();
        group.Volume = 1;
        group.Muted = false;
        AssertMix(0.015625f);
        second.Dispose();
        AssertMix(0.0625f);
        Assert.AreEqual(1f, group.Volume);
        child.Pause();
        AssertMix(0);
        child.Resume();
        Assert.IsTrue(voice.IsPlaying);
        AssertMix(0.0625f);
    }

    [TestMethod]
    public void RandomCueFadesToOneSampledGainAndKeepsItAcrossLoops()
    {
        using var first = _audio.CreateDecodedClip(new MemoryStream(Wave(256)));
        using var second = _audio.CreateCompressedClip(new MemoryStream(Wave(256)));
        AudioCue cue = new() { Clips = [first, second], VolumeRange = (0.5f, 0.75f) };
        var voice = _audio.Play(cue, new() { Volume = 0.5f, FadeIn = TimeSpan.FromMilliseconds(20), Loop = true });
        Assert.IsTrue(voice.Volume is >= 0.25f and <= 0.375f);
        float[] samples = new float[SampleRate / 50];
        _engine.Mix(samples);
        Assert.AreEqual(0.0625f * voice.Volume, samples[480], 0.001f);
        AssertMix(0.125f * voice.Volume);
        AssertMix(0.125f * voice.Volume);
    }

    [TestMethod]
    public void TransitionsBeforeFirstMixStartAtTheConfiguredGain()
    {
        using var clip = _audio.CreateDecodedClip(new MemoryStream(Wave(256)));
        var duration = TimeSpan.FromMilliseconds(20);
        var silent = _audio.Play(clip, new() { Loop = true, Volume = 0 });
        silent.Stop(duration);
        AssertMix(0);
        silent.Stop();

        using var bus = _audio.Master.CreateBus();
        bus.Volume = 0.5f;
        using var mix = _audio.CreateSnapshot().SetGain(bus, 0);
        mix.Activate(duration);
        bus.Play(clip, new() { Loop = true });
        float[] samples = new float[256];
        _engine.Mix(samples);
        Assert.AreEqual(0.0625f, samples[0], 0.0001f);
    }

    [TestMethod]
    public void FadesAndScheduledStopAdvanceOnAudioFramesWithoutGameUpdates()
    {
        using var clip = _audio.CreateDecodedClip(new MemoryStream(Wave(256)));
        var duration = TimeSpan.FromMilliseconds(20);
        var bus = _audio.Master.CreateBus();
        var voice = bus.Play(clip, new() { Loop = true, FadeIn = duration });
        float[] samples = new float[SampleRate / 50];
        _engine.Mix(samples);
        Assert.AreEqual(0.0625f, samples[480], 0.002f);
        AssertMix(0.125f);
        using var mix = _audio.CreateSnapshot().SetGain(bus, 0);
        mix.Activate(duration);
        _engine.Mix(samples.AsSpan(0, 480));
        mix.Deactivate(duration);
        _engine.Mix(samples);
        Assert.AreEqual(0.0625f, samples[0], 0.002f);
        Assert.AreEqual(0.09375f, samples[480], 0.002f);
        voice.SetVolume(0.5f, duration);
        _engine.Mix(samples);
        AssertMix(0.0625f);
        voice.Stop(duration);
        _engine.Mix(samples);
        Assert.AreEqual(0.03125f, samples[480], 0.002f);
        AssertMix(0);
        _audio.Update();
        Assert.IsFalse(voice.IsValid);
    }

    [TestMethod]
    public void PanAndPitchCanChangeOnAnAlreadyPlayingVoice()
    {
        var stereo = MiniAudioBackend.CreateOffline(SampleRate, 2);
        using AudioServer audio = new(stereo);
        using var clip = audio.CreateDecodedClip(new MemoryStream(Wave(8192)));
        var voice = audio.Play(clip, new() { Pan = -1 });
        float[] samples = new float[512];
        stereo.Mix(samples);
        Assert.IsGreaterThan(0f, samples[^2]);
        Assert.AreEqual(0f, samples[^1]);
        var position = voice.Position;
        voice.Pan = 1;
        voice.Pitch = 2;
        stereo.Mix(samples);
        Assert.AreEqual(0f, samples[^2]);
        Assert.IsGreaterThan(0f, samples[^1]);
        Assert.AreEqual(512d, (voice.Position - position).TotalSeconds * SampleRate, 2d);
        voice.Pitch = 1;
        position = voice.Position;
        stereo.Mix(samples);
        Assert.AreEqual(256d, (voice.Position - position).TotalSeconds * SampleRate, 2d);
    }

    [TestMethod]
    public void PausingTheParentBusFreezesPlaybackButMuteDoesNot()
    {
        using var clip = _audio.CreateCompressedClip(new MemoryStream(Wave(4096)));
        var parent = _audio.Master.CreateBus();
        var voice = parent.CreateBus().Play(clip);
        parent.Pause();
        AssertMix(0);
        Assert.AreEqual(TimeSpan.Zero, voice.Position);
        parent.Resume();
        AssertMix(0.125f);
        var beforeMute = voice.Position;
        parent.Muted = true;
        AssertMix(0);
        Assert.IsTrue(voice.Position > beforeMute);
        voice.Pause();
        parent.Muted = false;
        parent.Pause();
        parent.Resume();
        AssertMix(0);
        voice.Resume();
        AssertMix(0.25f);
    }

    private ContentManager<string> CreateContent(IBlobSource<string> source) =>
        new(config => config.UseAudio(_audio, source));

    private static byte[] Package(AudioLoadMode mode, int frames) => [.. "SLAU"u8, 1, (byte)mode, 1, 0, .. Wave(frames)];

    private void AssertMix(float expected)
    {
        Span<float> samples = stackalloc float[256];
        samples.Fill(float.NaN);
        _engine.Mix(samples);
        foreach (float sample in samples)
        {
            Assert.AreEqual(expected, sample, 0.0001f);
        }
    }

    private static byte[] Wave(int frames)
    {
        using MemoryStream bytes = new();
        using BinaryWriter writer = new(bytes);
        writer.Write("RIFF"u8);
        writer.Write(36 + frames * 2);
        writer.Write("WAVEfmt "u8);
        writer.Write(16);
        writer.Write((short)1);
        writer.Write((short)1);
        writer.Write(SampleRate);
        writer.Write(SampleRate * 2);
        writer.Write((short)2);
        writer.Write((short)16);
        writer.Write("data"u8);
        writer.Write(frames * 2);
        for (int i = 0; i < frames; i++)
        {
            writer.Write((short)(i < 256 ? 4096 : i < 4 * SampleRate ? 8192 : -8192));
        }
        return bytes.ToArray();
    }

    private sealed class ProbeStream : MemoryStream
    {
        internal ProbeStream(byte[] data) : base(data, writable: false) { }

        internal bool Seekable { get; init; } = true;
        internal Action? BeforeRead { get; set; }
        internal int Reader { get; private set; }
        internal int BytesRead { get; private set; }
        internal int CloseCount { get; private set; }
        public override bool CanSeek => Seekable && base.CanSeek;

        public override int Read(Span<byte> buffer)
        {
            Reader = Environment.CurrentManagedThreadId;
            BeforeRead?.Invoke();
            int count = base.Read(buffer[..Math.Min(buffer.Length, 193)]);
            BytesRead += count;
            return count;
        }

        protected override void Dispose(bool disposing)
        {
            CloseCount++;
            base.Dispose(disposing);
        }
    }
}
