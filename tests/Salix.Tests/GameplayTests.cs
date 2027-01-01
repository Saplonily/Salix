using System.Numerics;
using Salix.Gameplay;

namespace Salix.Tests;

[TestClass]
public sealed class GameplayTests
{
    [TestMethod]
    public void Defaults_AreIdleAndAnEmptyCountdownCanBeArmed()
    {
        Countdown countdown = default;
        Interval interval = default;
        Tween<Vector2> move = default;
        Assert.IsFalse(countdown.Update(1));
        Assert.AreEqual(0, interval.Update(1));
        Assert.AreEqual(0f, interval.Progress);
        Assert.IsFalse(move.Update(1));
        Assert.AreEqual(Vector2.Zero, move.Value);
        Assert.AreEqual(0f, move.Eased);
        Assert.ThrowsExactly<InvalidOperationException>(() => countdown.Start());
        Assert.ThrowsExactly<InvalidOperationException>(() => move.PlayForward());

        countdown.Start(1);
        countdown.Update(0.5f);
        countdown.Start(0.25f);
        Assert.IsTrue(countdown.Update(0.5f));
        Assert.AreEqual(0f, countdown.Remaining);
        Assert.IsFalse(countdown.Update(1));
        Assert.IsTrue(countdown.IsCompleted);
        countdown.Stop();
        Assert.IsFalse(countdown.IsCompleted);
        Assert.AreEqual(0f, countdown.Progress);
    }

    [TestMethod]
    [DataRow(60)]
    [DataRow(120)]
    public void FixedSteps_ReachTheDeadlineWithoutAnExtraTick(int rate)
    {
        Countdown countdown = new(1);
        Timeline playback = new(1);
        Interval interval = new(1);
        countdown.Start();
        playback.Start(reverse: true);
        float dt = 1f / rate;
        for (int i = 1; i < rate; i++)
        {
            Assert.IsFalse(countdown.Update(dt));
            Assert.IsFalse(playback.Update(dt));
            Assert.AreEqual(0, interval.Update(dt));
        }
        Assert.IsTrue(countdown.Update(dt));
        Assert.IsTrue(playback.Update(dt));
        Assert.AreEqual(1, interval.Update(dt));
        Assert.AreEqual(0f, playback.Position);
    }

    [TestMethod]
    public void ZeroStep_DoesNotFinishNearTheDeadline()
    {
        Countdown countdown = new(1);
        countdown.Start();
        Assert.IsFalse(countdown.Update(float.BitDecrement(1f)));
        Assert.IsFalse(countdown.Update(0));
        Assert.IsTrue(countdown.Update(countdown.Remaining));
    }

    [TestMethod]
    public void Interval_CountsWholePeriodsAndCarriesRemainders()
    {
        Interval interval = new(0.1f);
        Assert.AreEqual(7, interval.Update(0.7f));
        Assert.AreEqual(3, interval.Update(0.35f));
        Assert.AreEqual(0.5f, interval.Progress, 0.000001f);
        Assert.AreEqual(1, interval.Update(0.05f));
        Assert.AreEqual(0f, interval.Elapsed);
        Assert.ThrowsExactly<OverflowException>(() => interval.Update(float.MaxValue));
        Assert.AreEqual(0, interval.Update(0.08f));
        interval.Reset();
        Assert.AreEqual(0, interval.Update(0.08f));
    }

    [TestMethod]
    public void DirectionalPlayback_RetracesTheCurveWithoutRestarting()
    {
        var slide = Tween.FromTo(new Vector2(-320, 0), Vector2.Zero, 0.4f, Ease.CubicOut);
        slide.PlayBackward();
        Assert.IsFalse(slide.IsRunning);
        slide.PlayForward();
        slide.Update(0.1f);
        Vector2 quarter = slide.Value;
        slide.PlayForward();
        slide.Update(0.1f);
        Assert.AreEqual(-40f, slide.Value.X);
        slide.Pause();
        Assert.IsFalse(slide.Update(1));
        slide.PlayBackward();
        Assert.AreEqual(-40f, slide.Value.X);
        slide.Update(0.1f);
        Assert.AreEqual(quarter, slide.Value);
        slide.PlayBackward();
        Assert.IsTrue(slide.Update(0.1f));
        Assert.AreEqual(slide.From, slide.Value);
        slide.PlayBackward();
        Assert.IsFalse(slide.Update(1));
        Assert.IsTrue(slide.IsCompleted);
        slide.PlayForward();
        Assert.IsTrue(slide.Update(1));
        Assert.AreEqual(slide.To, slide.Value);
    }

    [TestMethod]
    public void BooleanPlaybackDirection_ResumesEachPlaybackTypeFromItsCurrentPosition()
    {
        Timeline timeline = new(1);
        timeline.Start();
        timeline.Update(0.4f);
        timeline.Play(false);
        timeline.Update(0.1f);
        Assert.AreEqual(0.3f, timeline.Progress, 0.000001f);
        Assert.IsTrue(timeline.IsReversed);

        Tween tween = new(1);
        tween.Start();
        tween.Update(0.4f);
        tween.Play(false);
        tween.Update(0.1f);
        Assert.AreEqual(0.3f, tween.Progress, 0.000001f);

        Tween<float> value = new(0, 10, 1, float.Lerp);
        value.Start();
        value.Update(0.4f);
        value.Play(false);
        value.Update(0.1f);
        Assert.AreEqual(0.3f, value.Progress, 0.000001f);
        Assert.AreEqual(3f, value.Value, 0.00001f);
        value.Play(true);
        value.Update(0.1f);
        Assert.AreEqual(0.4f, value.Progress, 0.000001f);
    }

    [TestMethod]
    public void PingPong_SeparatesReflectionFromPlaybackDirection()
    {
        Timeline timeline = new(2, PlaybackMode.PingPong);
        timeline.Start();
        Assert.IsFalse(timeline.Update(2));
        Assert.AreEqual(1f, timeline.Progress);
        timeline.Update(1);
        Assert.AreEqual(0.5f, timeline.Progress);
        Assert.IsFalse(timeline.IsReversed);
        timeline.PlayBackward();
        timeline.Update(1);
        Assert.AreEqual(1f, timeline.Progress);
        timeline.Pause();
        timeline.Resume();
        Assert.IsTrue(timeline.Update(3));
        Assert.AreEqual(0f, timeline.Position);
        Assert.IsFalse(timeline.Update(1));
        timeline.Start();
        Assert.IsTrue(timeline.Update(10));
        Assert.AreEqual(0f, timeline.Position);
        timeline.Stop();
        Assert.IsFalse(timeline.IsCompleted);
    }

    [TestMethod]
    [DataRow(PlaybackMode.Loop, 0f)]
    [DataRow(PlaybackMode.PingPongLoop, 1f)]
    public void Loops_WrapAtBoundariesAndKeepPhaseAcrossLargeSteps(PlaybackMode mode, float atOne)
    {
        Timeline timeline = new(1, mode);
        timeline.Start();
        Assert.IsFalse(timeline.Update(1));
        Assert.AreEqual(atOne, timeline.Progress);
        timeline.Update(5.25f);
        Assert.AreEqual(0.25f, timeline.Progress);
        timeline.Update(float.MaxValue);
        Assert.AreEqual(0.25f, timeline.Progress);
        timeline.PlayBackward();
        Assert.IsFalse(timeline.Update(2.5f));
        Assert.AreEqual(mode == PlaybackMode.Loop ? 0.75f : 0.25f, timeline.Progress);
        Assert.IsTrue(timeline.IsRunning);
    }

    [TestMethod]
    public void BuiltInCurves_PreserveBothEndpoints()
    {
        Easing[] curves =
        [
            Ease.Linear, Ease.SineIn, Ease.SineOut, Ease.SineInOut,
            Ease.QuadIn, Ease.QuadOut, Ease.QuadInOut, Ease.CubicIn, Ease.CubicOut, Ease.CubicInOut,
            Ease.QuartIn, Ease.QuartOut, Ease.QuartInOut, Ease.QuintIn, Ease.QuintOut, Ease.QuintInOut,
            Ease.CircIn, Ease.CircOut, Ease.CircInOut, Ease.ExpoIn, Ease.ExpoOut, Ease.ExpoInOut,
            Ease.BackIn, Ease.BackOut, Ease.BackInOut, Ease.ElasticIn, Ease.ElasticOut, Ease.ElasticInOut,
            Ease.BounceIn, Ease.BounceOut, Ease.BounceInOut
        ];
        foreach (Easing curve in curves)
        {
            Assert.AreEqual(0f, curve(0));
            Assert.AreEqual(1f, curve(1));
        }
    }

    [TestMethod]
    public void Tweens_PreserveOvershootAndSampleNewRangesWithoutRewinding()
    {
        Tween<float> scale = Tween.FromTo(0f, 1f, 1, Ease.BackOut);
        scale.Start();
        scale.Update(0.75f);
        Assert.IsGreaterThan(1f, scale.Value);
        scale.SetRange(10, 20);
        Assert.IsGreaterThan(20f, scale.Value);
        Assert.AreEqual(0.75f, scale.Progress);

        Easing easing = Ease.Combine(Ease.QuadIn, Ease.Reverse(Ease.QuadIn));
        Tween<int> index = new(0, 80, 1, static (a, b, t) => (int)float.Lerp(a, b, t), easing);
        index.Start();
        index.Update(0.25f);
        Assert.AreEqual(10, index.Value);
        index.Update(0.5f);
        Assert.AreEqual(70, index.Value);
    }

    [TestMethod]
    public void InvalidTimes_AreRejectedBeforeChangingPlayback()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new Countdown(0));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new Interval(float.PositiveInfinity));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new Timeline(float.NaN));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new Tween(1, mode: (PlaybackMode)42));
        Timeline timeline = new(1);
        timeline.Start();
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => timeline.Update(-1));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => timeline.Update(float.NaN));
        Assert.IsTrue(timeline.Update(1));
    }
}
