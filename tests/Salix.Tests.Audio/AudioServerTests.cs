using Salix.Audio;
using Salix.Audio.Dummy;
using Salix.IO;
using Salix.Resource;

namespace Salix.Tests.Audio;

[TestClass]
public sealed class AudioServerTests
{
    [TestMethod]
    public void UpdateRecyclesFinishedVoicesWithoutRevivingTheirHandles()
    {
        DummyAudioBackend clock = new();
        using AudioServer audio = new(clock);
        using var clip = audio.CreateDecodedClip(Stream.Null);
        var old = audio.Play(clip, new() { Pitch = 2 });
        clock.Advance(TimeSpan.FromMilliseconds(500));
        Assert.IsFalse(old.IsPlaying);
        Assert.IsTrue(old.IsValid);
        audio.Update();
        var current = audio.Play(clip, new() { Loop = true });
        old.Stop();
        Assert.Throws<ObjectDisposedException>(() => old.Pause());
        Assert.IsTrue(current.IsPlaying);
        current.Stop(TimeSpan.FromMilliseconds(100));
        clock.Advance(TimeSpan.FromMilliseconds(99));
        audio.Update();
        Assert.IsTrue(current.IsStopping);
        clock.Advance(TimeSpan.FromMilliseconds(1));
        audio.Update();
        Assert.IsFalse(current.IsValid);
        Assert.AreEqual(0, audio.VoiceCount);
    }

    [TestMethod]
    public void ParentPauseFreezesTheSubtreeAndPreservesLocalPauses()
    {
        DummyAudioBackend clock = new();
        using AudioServer audio = new(clock);
        using var clip = audio.CreateCompressedClip(Stream.Null);
        using var scene = audio.Master.CreateBus();
        var effects = scene.CreateBus();
        var local = effects.Play(clip);
        local.Pause();
        scene.Pause();
        var playing = effects.Play(clip);
        var independent = audio.Play(clip);
        var step = TimeSpan.FromMilliseconds(100);
        clock.Advance(step);
        Assert.IsTrue(playing.IsPaused);
        Assert.AreEqual(TimeSpan.Zero, playing.Position);
        Assert.AreEqual(step, independent.Position);
        scene.Resume();
        scene.Muted = true;
        clock.Advance(step);
        Assert.IsTrue(local.IsPaused);
        Assert.AreEqual(step, playing.Position);
        scene.Dispose();
        Assert.IsTrue(effects.IsDisposed);
        Assert.IsFalse(playing.IsValid);
        Assert.IsFalse(local.IsValid);
        Assert.IsTrue(independent.IsPlaying);
        Assert.AreEqual(1, audio.VoiceCount);
    }

    [TestMethod]
    public void NestedLimitsAdmitAtomicallyAndNeverStealAnUnrelatedVoice()
    {
        using AudioServer audio = new(new DummyAudioBackend()) { MaxVoices = 3 };
        using var scene = audio.Master.CreateBus();
        var child = scene.CreateBus();
        scene.MaxVoices = 2;
        scene.Overflow = VoiceOverflow.StopOldest;
        using var firstClip = audio.CreateDecodedClip(Stream.Null);
        using var secondClip = audio.CreateDecodedClip(Stream.Null);
        var other = audio.Play(firstClip);
        var high = child.Play(firstClip, new() { Priority = 5 });
        var low = scene.Play(secondClip, new() { Priority = 1 });
        Assert.IsFalse(child.Play(firstClip, new() { Priority = 10 }).IsValid);
        audio.Overflow = VoiceOverflow.StopLowestPriority;
        Assert.IsFalse(child.Play(firstClip).IsValid);
        Assert.IsTrue(low.IsValid);
        var replacement = child.Play(firstClip, new() { Priority = 2 });
        Assert.IsTrue(replacement.IsPlaying);
        Assert.IsTrue(high.IsPlaying);
        Assert.IsTrue(other.IsPlaying);
        Assert.IsFalse(low.IsValid);
        Assert.AreEqual(2, child.VoiceCount);
        Assert.AreEqual(3, audio.VoiceCount);
        scene.StopAll();
        Assert.IsTrue(other.IsPlaying);
        Assert.AreEqual(1, audio.VoiceCount);
    }

    [TestMethod]
    public void RejectionDoesNotOpenAStreamAndFailedReplacementLeavesTheOldVoicePlaying()
    {
        using AudioServer audio = new(new DummyAudioBackend()) { MaxVoices = 1 };
        using var resident = audio.CreateDecodedClip(Stream.Null);
        using var stream = audio.CreateStreamingClip(() => throw new IOException());
        var original = audio.Play(resident);
        Assert.IsFalse(audio.Play(stream).IsValid);
        audio.Overflow = VoiceOverflow.StopOldest;
        Assert.Throws<IOException>(() => audio.Play(stream));
        Assert.IsTrue(original.IsPlaying);
        var replacement = audio.Play(resident);
        Assert.IsFalse(original.IsValid);
        Assert.IsTrue(replacement.IsPlaying);
    }

    [TestMethod]
    public void SharedCueShufflesOnlySuccessfulPlaysAndKeepsBusLimitsIndependent()
    {
        using AudioServer audio = new(new DummyAudioBackend());
        var player = audio.Master.CreateBus();
        player.MaxVoices = 1;
        var crowd = audio.Master.CreateBus();
        crowd.MaxVoices = 1;
        crowd.Overflow = VoiceOverflow.StopOldest;
        List<int> opened = [];
        bool fail = false;
        AudioClip Step(int id) => audio.CreateStreamingClip(() =>
        {
            opened.Add(id);
            return fail ? throw new IOException() : new MemoryStream([1]);
        });
        AudioCue steps = new() { Clips = [Step(1), Step(2), Step(3)], Selection = AudioSelection.Shuffle };

        var first = player.Play(steps);
        Assert.IsFalse(player.Play(steps).IsValid);
        Assert.HasCount(1, opened);
        fail = true;
        Assert.Throws<IOException>(() => crowd.Play(steps));
        fail = false;
        var second = crowd.Play(steps);
        Assert.AreEqual(opened[1], opened[2]);
        crowd.Play(steps);
        Assert.IsTrue(first.IsPlaying);
        Assert.IsFalse(second.IsValid);
        CollectionAssert.AreEquivalent(new[] { 1, 2, 3 }, new[] { opened[0], opened[2], opened[3] });
        for (int i = 0; i < 3; i++) crowd.Play(steps);
        Assert.AreNotEqual(opened[3], opened[4]);
        CollectionAssert.AreEquivalent(new[] { 1, 2, 3 }, opened.GetRange(4, 3));
    }

    [TestMethod]
    public void CueCombinesMultipliersWithPerPlayOptionsWithoutChangingThem()
    {
        DummyAudioBackend clock = new();
        using AudioServer audio = new(clock) { MaxVoices = 1, Overflow = VoiceOverflow.StopLowestPriority };
        var clip = audio.CreateDecodedClip(Stream.Null);
        AudioCue cue = new() { Clips = [clip], VolumeRange = new(0.5f, 0.5f), PitchRange = new(1.5f, 1.5f) };
        AudioPlayOptions options = new() { Volume = 0.8f, Pitch = 2, Pan = -0.3f, Loop = true, Priority = 4 };
        var voice = audio.Play(cue, options);
        clock.Advance(TimeSpan.FromSeconds(0.5));
        Assert.AreEqual(TimeSpan.FromSeconds(0.5), voice.Position);
        Assert.AreEqual(0.4f, voice.Volume);
        Assert.AreEqual(3f, voice.Pitch);
        Assert.AreEqual(-0.3f, voice.Pan);
        Assert.IsFalse(audio.Play(clip).IsValid);
        var direct = audio.Play(clip, options);
        Assert.AreEqual(0.8f, direct.Volume);
        Assert.AreEqual(2f, direct.Pitch);
    }

    [TestMethod]
    public void CueRejectsInvalidRangesAndUnusableVariantsBeforeReplacingVoices()
    {
        using AudioServer audio = new(new DummyAudioBackend()) { MaxVoices = 1, Overflow = VoiceOverflow.StopOldest };
        using AudioServer other = new(new DummyAudioBackend());
        var clip = audio.CreateDecodedClip(Stream.Null);
        var second = audio.CreateDecodedClip(Stream.Null);
        var voice = audio.Play(clip);
        Assert.Throws<ArgumentException>(() => new AudioCue { Clips = [] });
        Assert.Throws<ArgumentOutOfRangeException>(() => new AudioCue { Clips = [clip], PitchRange = (0, 1) });
        Assert.Throws<ArgumentOutOfRangeException>(() => new AudioCue { Clips = [clip], VolumeRange = (1, 0) });
        Assert.Throws<ArgumentOutOfRangeException>(() => new AudioCue { Clips = [clip], VolumeRange = (0, float.NaN) });
        AudioCue loud = new() { Clips = [clip], VolumeRange = (2, 2) };
        Assert.Throws<ArgumentOutOfRangeException>(() => audio.Play(loud, new() { Volume = float.MaxValue }));
        AudioCue mixed = new() { Clips = [clip, other.CreateDecodedClip(Stream.Null)] };
        Assert.Throws<ArgumentException>(() => audio.Play(mixed));
        AudioCue cue = new() { Clips = [clip, second] };
        second.Dispose();
        Assert.Throws<ObjectDisposedException>(() => audio.Play(cue));
        Assert.IsTrue(voice.IsPlaying);
    }

    [TestMethod]
    public void AudioPackagesRejectInvalidHeadersAndRecheckTheBorrowedSource()
    {
        using AudioServer audio = new(new DummyAudioBackend());
        MemoryBlobSource<string> source = new();
        using ContentManager<string> content = new(config => config.UseAudio(audio, source));
        source.Add("test.audio", "SLAU"u8.ToArray());
        Assert.Throws<InvalidDataException>(() => content.Load<AudioClip>("test"));
        source.Add("test.audio", new byte[] { 83, 76, 65, 85, 1, 2, 1, 0, 42 });
        var clip = content.Load<AudioClip>("test");
        var voice = audio.Play(clip);
        source.Add("test.audio", new byte[] { 83, 76, 65, 85, 1, 0, 1, 0, 42 });
        Assert.Throws<InvalidDataException>(() => audio.Play(clip));
        content.UnloadAll();
        Assert.IsFalse(voice.IsValid);
        Assert.AreEqual(AudioLoadMode.Decoded, content.Load<AudioClip>("test").LoadMode);
    }

    [TestMethod]
    public void StreamFactoryCannotReleaseTheBusWhileCreatingAVoice()
    {
        using AudioServer audio = new(new DummyAudioBackend());
        using var bus = audio.Master.CreateBus();
        using var clip = audio.CreateStreamingClip(() =>
        {
            bus.Dispose();
            return new MemoryStream(new byte[1]);
        });
        Assert.Throws<InvalidOperationException>(() => bus.Play(clip));
        Assert.IsFalse(bus.IsDisposed);
        Assert.AreEqual(0, audio.VoiceCount);
        Assert.IsTrue(bus.Play(audio.CreateDecodedClip(Stream.Null)).IsPlaying);
    }

    [TestMethod]
    public void ServerReleasesEveryVoiceEvenIfOneStreamFailsToClose()
    {
        using AudioServer audio = new(new DummyAudioBackend());
        var bus = audio.Master.CreateBus();
        var snapshot = audio.CreateSnapshot().SetGain(bus, 0.5f);
        snapshot.Activate();
        using var remaining = new MemoryStream(new byte[1]);
        var first = audio.Play(audio.CreateStreamingClip(() => new BrokenStream()));
        var second = bus.Play(audio.CreateStreamingClip(() => remaining));
        Assert.Throws<AggregateException>(() => audio.Dispose());
        Assert.IsFalse(first.IsValid);
        Assert.IsFalse(second.IsValid);
        Assert.IsFalse(remaining.CanRead);
        Assert.IsTrue(bus.IsDisposed);
        Assert.IsTrue(snapshot.IsDisposed);
        audio.Dispose();
    }

    [TestMethod]
    public void RejectsCrossServerResourcesAndInvalidParametersBeforePlayback()
    {
        using AudioServer audio = new(new DummyAudioBackend());
        using AudioServer other = new(new DummyAudioBackend());
        using var clip = audio.CreateCompressedClip(Stream.Null);
        Assert.Throws<ArgumentException>(() => other.Play(clip));
        Assert.Throws<ArgumentException>(() => other.CreateSnapshot().SetGain(audio.Master, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => audio.Play(clip, new() { Pan = float.NaN }));
        Assert.Throws<ArgumentOutOfRangeException>(() => audio.Play(clip, new() { Pitch = 0 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => audio.Play(clip, new() { Volume = float.PositiveInfinity }));
        Assert.AreEqual(0, audio.VoiceCount);
    }

    private sealed class BrokenStream : MemoryStream
    {
        internal BrokenStream() : base(new byte[1]) { }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            throw new IOException();
        }
    }
}
