using System.Numerics;
using Salix.Actions;

namespace Salix.Tests;

[TestClass]
public sealed class PointerTrackerTests
{
    [TestMethod]
    public void Press_UsesSampleTimeAndAllowsSameWindowRegrabButNeverTakesOverAHeldFinger()
    {
        HostHarness host = new();
        PointerTracker drag = new();
        List<PointerContactId> accepted = [];
        List<TrackedPointer<ValueTuple>> samples = [];
        host.Game.UpdateAction = (context, _) =>
        {
            var input = context.FrameInput.Transformed(Matrix3x2.CreateScale(2, 3) * Matrix3x2.CreateTranslation(1, 5));
            foreach (var change in drag.Process(input))
            {
                if (change.TryGetPress(out var press))
                {
                    if (press.TryCapture()) accepted.Add(press.ContactId);
                }
                else if (change.TryGetTracked(out var tracked)) samples.Add(tracked);
                else Assert.Fail();
            }
            Assert.IsFalse(drag.IsOccupied);
        };
        host.Run(1, (sink, _) =>
        {
            sink.OnTouchDown(7, 1, 2, TouchTool.Stylus, 0.7f, 12);
            sink.OnTouchDown(2, 1, 2);
            sink.OnTouchMove(7, 3, 5, 0.2f, 12.25);
            sink.OnTouchUp(7, 4, 6, timestampSeconds: 12.5);
            sink.OnTouchMove(2, 9, 9);
            sink.OnTouchDown(7, 8, 9);
            sink.OnTouchCancel(7);
            sink.OnTouchUp(2, 9, 9);
        });
        Assert.HasCount(2, accepted);
        Assert.AreNotEqual(accepted[0], accepted[1]);
        Assert.HasCount(3, samples);
        var move = samples[0];
        Assert.IsTrue(move.Moved && move.Pointer.IsTouch);
        Assert.AreEqual(accepted[0], move.ContactId);
        Assert.AreEqual(new Vector2(3, 11), move.StartPosition);
        Assert.AreEqual(new Vector2(7, 20), move.Position);
        Assert.AreEqual(new Vector2(4, 9), move.Displacement);
        Assert.AreEqual(0.25, move.DurationSeconds);
        Assert.AreEqual(0.2f, move.Pressure);
        Assert.AreEqual(TouchTool.Stylus, move.Tool);
        Assert.IsFalse(move.TryGetEnded(out _));
        Assert.IsTrue(samples[1].Released);
        Assert.IsTrue(samples[1].TryGetEnded(out var ended));
        Assert.AreEqual(new Vector2(6, 12), ended.Delta);
        Assert.AreEqual(new Vector2(2, 3), samples[1].Delta);
        Assert.AreEqual(accepted[1], samples[2].ContactId);
        Assert.IsTrue(samples[2].Canceled);
    }

    [TestMethod]
    public void Active_UsesCurrentViewWhileIdleAndLosesMissingContactsBeforeNewPresses()
    {
        HostHarness host = new();
        PointerTracker<string> tracker = new(StringComparer.OrdinalIgnoreCase);
        List<string> changes = [];
        PointerContactId first = default;
        host.Game.UpdateAction = (context, time) =>
        {
            var input = context.FrameInput.Transformed(Matrix3x2.CreateTranslation(time.FrameCount, 0));
            foreach (var change in tracker.Process(input))
            {
                if (change.TryGetPress(out var press))
                {
                    string slot = press.TryCapture("pad") ? "pad" : "key";
                    if (slot == "key") Assert.IsTrue(press.TryCapture(slot));
                    changes.Add(slot);
                }
                else if (change.TryGetLost(out var lost))
                {
                    if (lost.Slot == "pad") Assert.AreEqual(first, lost.ContactId);
                    changes.Add("lost " + lost.Slot);
                }
                else Assert.Fail();
            }
            Assert.IsTrue(tracker.TryGetActive("PAD", out var pad));
            if (time.FrameCount == 0) first = pad.Id;
            if (time.FrameCount == 1)
            {
                Assert.IsFalse(pad.Started);
                Assert.AreEqual(new Vector2(4, 2), pad.StartPosition);
                Assert.AreEqual(input.TimestampSeconds - 2, pad.DurationSeconds);
                List<string> active = [];
                foreach (var (slot, contact) in tracker.Active) active.Add($"{slot}:{contact.Pointer.Id}");
                CollectionAssert.AreEqual(new[] { "pad:3", "key:4" }, active);
            }
        };
        host.Run(3, (sink, frame) =>
        {
            if (frame == 0)
            {
                sink.OnTouchDown(3, 3, 2, timestampSeconds: 2);
                sink.OnTouchDown(4, 4, 2);
            }
            if (frame == 2)
            {
                sink.OnWindowFocusChanged(false);
                sink.OnWindowFocusChanged(true);
                sink.OnTouchDown(3, 0, 0);
            }
        });
        CollectionAssert.AreEqual(new[] { "pad", "key", "lost pad", "lost key", "pad" }, changes);
        Assert.AreEqual(1, tracker.Count);
    }

    [TestMethod]
    public void Mouse_SharedMoveSurvivesReleaseDuringDeliveryAndIndependentObservers()
    {
        HostHarness host = new();
        PointerTracker<MouseButton> buttons = new();
        PointerTracker<PointerId> pointers = new();
        List<MouseButton> moves = [];
        List<MouseButton> independent = [];
        host.Game.UpdateAction = (context, _) =>
        {
            foreach (var change in buttons.Process(context.FrameInput))
            {
                if (change.TryGetPress(out var press)) Assert.IsTrue(press.TryCapture(press.Button!.Value));
                else if (change.TryGetTracked(out var tracked))
                {
                    Assert.AreEqual(tracked.Slot, tracked.Button);
                    if (tracked.Moved)
                    {
                        moves.Add(tracked.Slot);
                        if (tracked.Slot == MouseButton.Left) Assert.IsTrue(buttons.Release(tracked.Slot));
                    }
                    else Assert.IsTrue(tracked.Canceled && tracked.Slot == MouseButton.Right);
                }
                else Assert.Fail();
            }
            foreach (var change in pointers.Process(context.FrameInput))
            {
                if (change.TryGetPress(out var press)) press.TryCapture(press.Pointer);
                else if (change.TryGetTracked(out var tracked) && tracked.Moved) independent.Add(tracked.Button!.Value);
            }
        };
        host.Run(1, (sink, _) =>
        {
            sink.OnMouseMove(1, 1);
            sink.OnMouseButton(MouseButton.Left, true);
            sink.OnMouseButton(MouseButton.Right, true);
            sink.OnMouseMove(3, 4);
            sink.OnMouseButton(MouseButton.Left, false);
            sink.OnMouseMove(8, 9);
            sink.OnMouseButtonCancel(MouseButton.Right);
        });
        CollectionAssert.AreEqual(new[] { MouseButton.Left, MouseButton.Right, MouseButton.Right }, moves);
        CollectionAssert.AreEqual(new[] { MouseButton.Left }, independent);
        Assert.AreEqual(0, buttons.Count);
    }

    [TestMethod]
    public void Break_ReportsUnreadTerminationKeepsSurvivorAndSkipsUnseenPresses()
    {
        HostHarness host = new();
        PointerTracker<int> tracker = new();
        List<int> lost = [];
        host.Game.UpdateAction = (context, time) =>
        {
            foreach (var change in tracker.Process(context.FrameInput))
            {
                if (change.TryGetPress(out var press))
                {
                    Assert.IsTrue(press.TryCapture(press.Pointer.Id));
                    if (press.Pointer.Id == 1) break;
                }
                else if (change.TryGetLost(out var loss)) lost.Add(loss.Slot);
                else Assert.Fail();
            }
            if (time.FrameCount < 2)
            {
                Assert.AreEqual(1, tracker.Count);
                Assert.IsTrue(tracker.TryGetActive(1, out _));
            }
            if (time.FrameCount == 1) tracker.Reset();
        };
        host.Run(3, (sink, frame) =>
        {
            if (frame == 0)
            {
                sink.OnTouchDown(0, 1, 1);
                sink.OnTouchDown(1, 2, 2);
                sink.OnTouchDown(2, 3, 3);
                sink.OnTouchUp(0, 4, 4);
            }
            else if (frame == 2) sink.OnTouchUp(1, 5, 5);
        });
        CollectionAssert.AreEqual(new[] { 0 }, lost);
        Assert.AreEqual(0, tracker.Count);
    }

    [TestMethod]
    public void FixedInput_DiscardDuringProcessingLosesUnreadEndButNotTheOtherCapture()
    {
        HostHarness host = new() { FixedUpdateRate = 8 };
        PointerTracker<int> tracker = new();
        List<int> lost = [];
        host.Game.FixedUpdateAction = _ =>
        {
            foreach (var change in tracker.Process(host.Game.FixedInput))
            {
                if (change.TryGetPress(out var press))
                {
                    Assert.IsTrue(press.TryCapture(press.Pointer.Id));
                    if (press.Pointer.Id == 2) host.Game.Context.DiscardPendingFixedInput();
                }
                else if (change.TryGetLost(out var loss)) lost.Add(loss.Slot);
                else Assert.Fail();
            }
            if (host.Game.FixedUpdates.Count == 2)
            {
                Assert.IsTrue(tracker.TryGetActive(2, out var held));
                Assert.AreEqual(new Vector2(8, 9), held.Position);
            }
        };
        host.Tick(1, 0.25, (sink, _) =>
        {
            sink.OnTouchDown(1, 0, 0);
            sink.OnTouchDown(2, 8, 9);
            sink.OnTouchUp(1, 2, 3);
        });
        CollectionAssert.AreEqual(new[] { 1 }, lost);
    }

    [TestMethod]
    public void Processing_RejectsReentryReplayAndExpiredPresses()
    {
        HostHarness host = new();
        PointerTracker<int> tracker = new();
        host.Game.UpdateAction = (context, _) =>
        {
            InputContext input = context.FrameInput;
            void Replay() { foreach (var change in tracker.Process(input)) Assert.Fail(); }
            var cursor = tracker.Process(input).GetEnumerator();
            Assert.IsTrue(cursor.MoveNext());
            Assert.ThrowsExactly<InvalidOperationException>(Replay);
            Assert.ThrowsExactly<InvalidOperationException>(() => tracker.TryGetActive(0, out var contact));
            Assert.IsTrue(cursor.Current.TryGetPress(out var press));
            Assert.IsTrue(press.TryCapture(0));
            AssertExpired(press);
            var copy = cursor;
            Assert.IsTrue(cursor.MoveNext());
            copy.Dispose();
            AssertExpired(press);
            Assert.IsTrue(cursor.Current.TryGetPress(out var next));
            cursor.Dispose();
            AssertExpired(next);
            Assert.ThrowsExactly<InvalidOperationException>(Replay);
        };
        host.Run(1, (sink, _) =>
        {
            sink.OnTouchDown(0, 0, 0);
            sink.OnTouchDown(1, 0, 0);
        });

        static void AssertExpired(PointerPress<int> press)
        {
            try
            {
                press.TryCapture(1);
                Assert.Fail();
            }
            catch (InvalidOperationException) { }
        }
    }
}
