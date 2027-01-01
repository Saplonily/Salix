using System.Numerics;

namespace Salix.Tests;

[TestClass]
public sealed class InputContextTests
{
    [TestMethod]
    public void DefaultLoop_LeavesFixedInputEmptyAndAllowsDiscard()
    {
        HostHarness harness = new();
        harness.Game.UpdateAction = (context, _) =>
        {
            context.DiscardPendingFixedInput();
            Assert.AreEqual(3, context.FrameInput.Events.Count);
            InputContext input = context.FixedInput.Transformed(Matrix3x2.CreateTranslation(1, 2));
            Assert.AreEqual(Vector2.Zero, input.MousePosition);
            Assert.IsFalse(input.IsKeyDown(KeyCode.W));
            Assert.IsEmpty(input.TextCharacters);
            Assert.AreEqual(0, input.Events.Count);
        };

        harness.Run(3, (sink, frame) =>
        {
            sink.OnMouseMove(3, 4);
            sink.OnKeyEvent(KeyCode.W, true, frame > 0);
            sink.OnTextInput('w');
        });
        Assert.IsEmpty(harness.Game.FixedUpdates);
    }

    [TestMethod]
    public void Transformed_MapsEachClickAndMotionInOrderWithoutChangingScrollOrText()
    {
        HostHarness harness = new();
        harness.Game.UpdateAction = (context, _) =>
        {
            InputContext input = new InputContext(context.Input)
                .Transformed(Matrix3x2.CreateTranslation(-1, -2))
                .Transformed(Matrix3x2.CreateScale(2, 3));
            Assert.AreEqual(new Vector2(8, 9), context.FrameInput.MousePosition);
            Assert.AreEqual(new Vector2(14, 21), input.MousePosition);
            Assert.AreEqual(new Vector2(16, 27), input.MouseDelta);
            Assert.AreEqual(new Vector2(-2, 12), input.RelativeMouseDelta);
            Assert.AreEqual(new Vector2(1, -2), input.MouseWheelDelta);
            Assert.IsTrue(input.IsKeyPressed(KeyCode.Shift));
            Assert.IsTrue(input.IsMouseButtonReleased(MouseButton.Left));

            List<InputEvent> events = [];
            foreach (InputEvent item in input.Events)
            {
                events.Add(item);
            }

            Assert.HasCount(10, events);
            Assert.AreEqual(InputEventKind.MouseMove, events[0].Kind);
            Assert.AreEqual((InputEventKind.MouseButton, MouseButton.Left, true, new Vector2(4, 6)),
                (events[1].Kind, events[1].Button, events[1].IsDown, events[1].Position));
            Assert.IsFalse(events[2].IsDown);
            Assert.AreEqual(new Vector2(10, 15), events[3].Delta);
            Assert.AreEqual((InputEventKind.MouseButton, true, new Vector2(14, 21)),
                (events[4].Kind, events[4].IsDown, events[4].Position));
            Assert.AreEqual((InputEventKind.Key, KeyCode.LeftShift, true, false),
                (events[5].Kind, events[5].Key, events[5].IsDown, events[5].IsRepeat));
            Assert.IsTrue(events[6].IsRepeat);
            Assert.AreEqual((InputEventKind.TextInput, 0x1F600u), (events[7].Kind, events[7].CodePoint));
            Assert.AreEqual((InputEventKind.MouseWheel, new Vector2(1, -2)), (events[8].Kind, events[8].Delta));
            Assert.AreEqual((InputEventKind.MouseMoveRelative, new Vector2(-2, 12)), (events[9].Kind, events[9].Delta));
        };

        harness.Run(1, (sink, _) =>
        {
            sink.OnMouseMove(3, 4);
            sink.OnMouseButton(MouseButton.Left, true);
            sink.OnMouseButton(MouseButton.Left, false);
            sink.OnMouseMove(8, 9);
            sink.OnMouseButton(MouseButton.Left, true);
            sink.OnKeyEvent(KeyCode.LeftShift, true, false);
            sink.OnKeyEvent(KeyCode.LeftShift, true, true);
            sink.OnTextInput(0x1F600);
            sink.OnMouseWheel(1, -2);
            sink.OnMouseMoveRelative(-1, 4);
        });
    }

    [TestMethod]
    public void Contacts_KeepSamplesAndDistinguishReusedTouchIdsInTheViewSpace()
    {
        HostHarness host = new();
        host.Game.UpdateAction = (context, time) =>
        {
            InputContext input = context.FrameInput.Transformed(Matrix3x2.CreateScale(2, 3) * Matrix3x2.CreateTranslation(5, -1));
            PointerContactCollection contacts = input.PointerContacts;
            Assert.AreEqual(3, contacts.Count);
            Assert.AreEqual(1, contacts.Active.Count);
            Assert.AreEqual(2, contacts.Ended.Count);
            PointerContact first = contacts.Ended[0];
            PointerContact last = contacts.Ended[1];
            Assert.IsTrue(first.Started && first.Released);
            Assert.AreEqual(0, first.StartEventIndex);
            Assert.AreEqual(4, first.EndEventIndex);
            Assert.AreEqual(new Vector2(2, 6), first.Delta);
            Assert.AreEqual(0.03, first.DurationSeconds, 1e-9);
            Assert.AreEqual(first.Pointer, last.Pointer);
            Assert.AreNotEqual(first.Id, last.Id);
            Assert.IsTrue(contacts.TryGet(last.Id, out PointerContact canceled));
            Assert.IsTrue(canceled.Started && canceled.Canceled && !canceled.Released);
            Assert.AreEqual(TouchTool.Eraser, canceled.Tool);
            Assert.AreEqual(new Vector2(13, 20), canceled.Position);
            PointerContact touch = contacts.Active[0];
            Assert.AreEqual(42, touch.Pointer.Id);
            Assert.AreEqual(PointerType.Touch, touch.Pointer.Type);
            Assert.IsNull(touch.Button);
            Assert.AreEqual(TouchTool.Stylus, touch.Tool);
            Assert.AreEqual(1.25f, touch.Pressure);
            Assert.AreEqual(10.02, touch.StartTimestampSeconds);
            Assert.AreEqual(new Vector2(7, 5), touch.StartPosition);
            Assert.AreEqual(new Vector2(15, 17), touch.Position);
            Assert.AreEqual(new Vector2(8, 12), touch.Delta);
            Assert.AreEqual(touch.Displacement, touch.Delta);
            Assert.AreEqual(input.TimestampSeconds - 10.02, touch.DurationSeconds);
            Assert.AreEqual(touch.Id, contacts[1].Id);
            Assert.AreEqual(Vector2.Zero, context.Input.MousePosition);
            Assert.IsFalse(input.IsMouseButtonPressed(MouseButton.Left));
            Assert.IsFalse(context.FixedInput.PointerContacts.TryGet(touch.Id, out _));
            Assert.AreEqual(7, input.PointerEvents.Count);
            PointerEvent move = input.PointerEvents[2];
            Assert.AreEqual((PointerEventKind.Move, 3, touch.Pointer), (move.Kind, move.EventIndex, move.Pointer));
            Assert.AreEqual(new Vector2(11, 8), move.Position);
            Assert.AreEqual(new Vector2(4, 3), move.Delta);
            Assert.AreEqual(0.2f, move.Pressure);
            Assert.AreEqual(TouchTool.Stylus, move.Tool);
            Assert.AreEqual(PointerEventKind.Cancel, input.PointerEvents[5].Kind);

            InputEventCollection events = input.Events;
            Assert.AreEqual(9, events.Count);
            Assert.AreEqual((InputEventKind.Key, KeyCode.W), (events[1].Kind, events[1].Key));
            Assert.AreEqual((InputEventKind.TouchUp, 9, new Vector2(2, 6)), (events[4].Kind, events[4].TouchId, events[4].Delta));
            Assert.AreEqual(TouchTool.Finger, events[4].TouchTool);
            Assert.AreEqual((TouchTool.Eraser, 9), (events[5].TouchTool, events[5].TouchId));
            Assert.AreEqual((InputEventKind.TouchCancel, new Vector2(13, 20)), (events[6].Kind, events[6].Position));
            Assert.IsNull(events[6].Pressure);
            Assert.AreEqual(new Vector2(4, 9), events[7].Delta);
            Assert.AreEqual(1.25f, events[7].Pressure);
            Assert.AreEqual(TouchTool.Stylus, events[7].TouchTool);
            Assert.AreEqual(0x1F600u, events[8].CodePoint);
            Assert.AreEqual(10.02, events[2].TimestampSeconds);
            Assert.AreEqual(10.01, events[3].TimestampSeconds);
        };
        host.Tick(1, 0, (sink, _) =>
        {
            sink.OnTouchDown(9, 10, 20, TouchTool.Finger, timestampSeconds: 10);
            sink.OnKeyEvent(KeyCode.W, true, false, 10.01);
            sink.OnTouchDown(42, 1, 2, TouchTool.Stylus, 0, 10.02);
            sink.OnTouchMove(42, 3, 3, 0.2f, 10.01);
            sink.OnTouchUp(9, 11, 22, timestampSeconds: 10.03);
            sink.OnTouchDown(9, 4, 7, TouchTool.Eraser, timestampSeconds: 10.03);
            sink.OnTouchCancel(9, 10.03);
            sink.OnTouchMove(42, 5, 6, 1.25f, 10.04);
            sink.OnTextInput(0x1F600, 10.04);
        });
    }

    [TestMethod]
    public void MouseButtons_ShareOneMotionSampleAndEndIndependently()
    {
        HostHarness host = new();
        host.Game.UpdateAction = (context, _) =>
        {
            InputContext input = context.FrameInput;
            PointerContactCollection contacts = input.PointerContacts;
            Assert.AreEqual(2, contacts.Count);
            PointerContact left = contacts[0];
            PointerContact right = contacts[1];
            Assert.AreEqual(PointerType.Mouse, left.Pointer.Type);
            Assert.AreEqual(left.Pointer, right.Pointer);
            Assert.AreNotEqual(left.Id, right.Id);
            Assert.AreEqual(MouseButton.Left, left.Button);
            Assert.IsTrue(left.Canceled && right.Released);
            Assert.AreEqual(0, left.DurationSeconds);
            Assert.AreEqual(right.Id, contacts.Ended[0].Id);
            Assert.AreEqual(left.Id, contacts.Ended[1].Id);
            Assert.AreEqual(new Vector2(6, 7), left.Delta);
            Assert.AreEqual(new Vector2(4, 2), right.Delta);
            Assert.AreEqual(0, contacts.Active.Count);
            Assert.IsFalse(input.IsMouseButtonDown(MouseButton.Left));
            Assert.IsFalse(input.IsMouseButtonReleased(MouseButton.Left));
            Assert.IsTrue(input.IsMouseButtonReleased(MouseButton.Right));
            List<PointerEvent> samples = [];
            foreach (PointerEvent item in input.PointerEvents) samples.Add(item);
            Assert.HasCount(7, samples);
            Assert.AreEqual(PointerEventKind.Move, samples[0].Kind);
            Assert.IsNull(samples[3].Button);
            Assert.AreEqual(4, samples[3].EventIndex);
            Assert.AreEqual(PointerEventKind.Cancel, samples[6].Kind);
            Assert.AreEqual(MouseButton.Left, samples[6].Button);
            InputState state = input.InitialState;
            foreach (InputEvent item in input.Events) state.Apply(item);
            Assert.IsFalse(state.IsMouseButtonDown(MouseButton.Left));
        };
        host.Tick(1, 0, (sink, _) =>
        {
            sink.OnMouseMove(1, 2);
            sink.OnMouseButton(MouseButton.Left, true, 11);
            sink.OnMouseButton(MouseButton.Right, true);
            sink.OnMouseWheel(0, 1);
            sink.OnMouseMove(5, 4);
            sink.OnMouseButton(MouseButton.Right, false);
            sink.OnMouseMove(7, 9);
            sink.OnMouseButtonCancel(MouseButton.Left, 10);
            sink.OnMouseMoveRelative(1, 2);
        });
    }

    [TestMethod]
    public void EndedContacts_ExpirePerWindowWhileHeldContactsKeepTheirIdentity()
    {
        HostHarness host = new() { FixedUpdateRate = 8 };
        PointerContactId ended = default;
        PointerContactId held = default;
        host.Game.UpdateAction = (context, time) =>
        {
            PointerContactCollection contacts = context.FrameInput.PointerContacts;
            if (time.FrameCount == 0)
            {
                ended = contacts.Ended[0].Id;
                held = contacts.Active[0].Id;
                Assert.IsTrue(context.FixedInput.PointerContacts.TryGet(ended, out _));
                return;
            }
            Assert.IsFalse(contacts.TryGet(ended, out _));
            Assert.IsTrue(contacts.TryGet(held, out PointerContact up));
            Assert.IsTrue(up.Released && !up.Started);
            Assert.AreEqual(new Vector2(2, 2), up.Delta);
            Assert.AreEqual(new Vector2(5, 6), up.Displacement);
            Assert.AreEqual(0, up.EndEventIndex);
            Assert.AreEqual(1, contacts.Started.Count);
            Assert.AreEqual(contacts.Active[0].Id, contacts.Started[0].Id);
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => _ = contacts.Started[-1]);
            Assert.AreEqual(1, context.FixedInput.PointerContacts.Count);
            Assert.AreEqual(contacts.Started[0].Id, context.FixedInput.PointerContacts.Active[0].Id);
            Assert.AreEqual(0, context.FixedInput.PointerContacts.Started.Count);
        };
        host.Game.FixedUpdateAction = _ =>
        {
            PointerContactView ends = host.Game.FixedInput.PointerContacts.Ended;
            Assert.AreEqual(2, ends.Count);
            Assert.AreEqual(ended, ends[0].Id);
            Assert.AreEqual(held, ends[1].Id);
            Assert.IsTrue(ends[1].Started);
            Assert.AreEqual(4, ends[1].EndEventIndex);
            Assert.AreEqual(new Vector2(5, 6), ends[1].Delta);
        };
        host.Tick(2, 0.0625, (sink, frame) =>
        {
            if (frame == 0)
            {
                sink.OnTouchDown(0, 0, 0);
                sink.OnTouchDown(1, 0, 0);
                sink.OnTouchUp(0, 0, 0);
                sink.OnTouchMove(1, 3, 4);
            }
            else
            {
                sink.OnTouchUp(1, 5, 6);
                sink.OnTouchDown(1, 2, 3);
            }
        });
    }

    [TestMethod]
    public void FixedTouch_RetainsContactButOnlyDeliversMotionAndSamplesOnce()
    {
        HostHarness host = new() { FixedUpdateRate = 8 };
        host.Game.FixedUpdateAction = _ =>
        {
            bool first = host.Game.FixedUpdates.Count == 1;
            InputContext input = host.Game.FixedInput;
            Assert.AreEqual(first ? 3 : 0, input.Events.Count);
            Assert.AreEqual(host.Game.FrameInput.TimestampSeconds, input.TimestampSeconds);
            PointerContact frame = host.Game.FrameInput.PointerContacts.Active[0];
            Assert.IsTrue(input.PointerContacts.TryGet(frame.Id, out PointerContact touch));
            Assert.IsFalse(frame.Started);
            Assert.AreEqual(first, touch.Started);
            Assert.AreEqual(first ? 1 : 0, input.PointerContacts.Started.Count);
            Assert.AreEqual(0, host.Game.FrameInput.PointerContacts.Started.Count);
            Assert.AreEqual(first ? 3 : 0, input.PointerEvents.Count);
            Assert.AreEqual(first ? new Vector2(5, 4) : Vector2.Zero, touch.Delta);
            Assert.AreEqual(new Vector2(1, 2), touch.StartPosition);
            Assert.AreEqual(new Vector2(6, 6), touch.Position);
            Assert.AreEqual(new Vector2(3, 1), frame.Delta);
            if (first)
            {
                Assert.AreEqual(2.75, input.Events[1].TimestampSeconds);
                Assert.AreEqual(host.Game.FrameInput.Events[0].TimestampSeconds, input.Events[2].TimestampSeconds);
                Assert.IsTrue(input.Events[2].TimestampSeconds > 0 && input.Events[2].TimestampSeconds <= input.TimestampSeconds);
            }
        };
        using SalixApplication app = host.Build();
        app.Start(host.Game);
        host.Platform.Pump = sink =>
        {
            sink.OnTouchDown(4, 1, 2, timestampSeconds: 2.5);
            sink.OnTouchMove(4, 3, 5, timestampSeconds: 2.75);
        };
        app.Tick(0);
        host.Platform.Pump = sink => sink.OnTouchMove(4, 6, 6);
        app.Tick(0.25);
        Assert.HasCount(2, host.Game.FixedUpdates);
    }

    [TestMethod]
    public void DiscardFixedTouch_KeepsContactUntilFocusLossAndIgnoresOrphanedSamples()
    {
        HostHarness host = new() { FixedUpdateRate = 1 };
        host.Game.UpdateAction = (context, time) =>
        {
            if (time.FrameCount == 0)
            {
                context.DiscardPendingFixedInput();
                Assert.AreEqual(0, context.FixedInput.Events.Count);
                PointerContact held = context.FixedInput.PointerContacts.Active[0];
                Assert.IsFalse(held.Started);
                Assert.AreEqual(Vector2.Zero, held.Delta);
                Assert.AreEqual(Vector2.One, context.FrameInput.PointerContacts[0].Delta);
                return;
            }
            Assert.AreEqual(0, context.FrameInput.PointerContacts.Count);
            Assert.AreEqual(0, context.FrameInput.Events.Count);
            Assert.AreEqual(0, context.FixedInput.PointerContacts.Count);
            Assert.AreEqual(0, context.FixedInput.Events.Count);
        };
        host.Tick(2, 0, (sink, frame) =>
        {
            if (frame == 0)
            {
                sink.OnTouchDown(0, 0, 0);
                sink.OnTouchMove(0, 1, 1);
            }
            else
            {
                sink.OnWindowFocusChanged(false);
                sink.OnWindowFocusChanged(true);
                sink.OnTouchMove(0, 2, 2);
                sink.OnTouchUp(0, 3, 3);
            }
        });
    }

    [TestMethod]
    public void InitialState_ReplaysHeldButtonsAndMergedModifiersWithoutChangingTheWindow()
    {
        HostHarness harness = new();
        harness.Game.UpdateAction = (context, time) =>
        {
            if (time.FrameCount == 0) return;
            InputContext input = context.FrameInput;
            InputState state = input.InitialState;
            Assert.IsTrue(state.IsKeyDown(KeyCode.Control));
            Assert.IsTrue(state.IsMouseButtonDown(MouseButton.Extra1));
            Assert.IsFalse(state.Apply(input.Events[0]));
            Assert.IsTrue(state.Apply(input.Events[1]));
            Assert.IsTrue(state.Apply(input.Events[2]));
            Assert.IsTrue(state.IsKeyDown(KeyCode.Control));
            Assert.IsFalse(input.IsKeyDown(KeyCode.Control));
            Assert.IsFalse(state.Apply(input.Events[3]));
            Assert.IsTrue(state.Apply(input.Events[4]));
            Assert.IsTrue(state.Apply(input.Events[5]));
            Assert.IsFalse(state.IsKeyDown(KeyCode.Control));
            Assert.IsFalse(state.IsMouseButtonDown(MouseButton.Extra1));
            Assert.IsTrue(input.InitialState.IsKeyDown(KeyCode.LeftControl));
        };
        harness.Run(2, (sink, frame) =>
        {
            if (frame == 0)
            {
                sink.OnKeyEvent(KeyCode.LeftControl, true, false);
                sink.OnMouseButton(MouseButton.Extra1, true);
                return;
            }
            sink.OnKeyEvent(KeyCode.LeftControl, true, true);
            sink.OnKeyEvent(KeyCode.RightControl, true, false);
            sink.OnKeyEvent(KeyCode.LeftControl, false, false);
            sink.OnMouseMove(15, 20);
            sink.OnKeyEvent(KeyCode.RightControl, false, false);
            sink.OnMouseButton(MouseButton.Extra1, false);
        });
    }

    [TestMethod]
    public void DiscardPendingFixedInput_CutsOnlyTheFixedWindowAtTheCall()
    {
        HostHarness harness = new() { FixedUpdateRate = 60 };
        harness.Game.UpdateAction = (context, time) =>
        {
            if (time.FrameCount != 0) return;

            InputContext input = context.FixedInput;
            context.DiscardPendingFixedInput();
            Assert.IsTrue(input.InitialState.IsKeyDown(KeyCode.Space));
            Assert.IsTrue(input.InitialState.IsMouseButtonDown(MouseButton.Left));
            Assert.IsFalse(context.FrameInput.InitialState.IsKeyDown(KeyCode.Space));
            Assert.IsTrue(input.IsKeyDown(KeyCode.Space));
            Assert.IsTrue(input.IsMouseButtonDown(MouseButton.Left));
            Assert.AreEqual(new Vector2(10, 20), input.MousePosition);
            Assert.IsFalse(input.IsKeyPressed(KeyCode.Space));
            Assert.IsFalse(input.IsKeyReleased(KeyCode.W));
            Assert.IsFalse(input.IsMouseButtonPressed(MouseButton.Left));
            Assert.AreEqual(Vector2.Zero, input.MouseDelta);
            Assert.AreEqual(Vector2.Zero, input.RelativeMouseDelta);
            Assert.AreEqual(Vector2.Zero, input.MouseWheelDelta);
            Assert.IsEmpty(input.TextCharacters);
            Assert.AreEqual(0, input.Events.Count);
            Assert.IsTrue(context.FrameInput.IsKeyPressed(KeyCode.Space));
            Assert.AreEqual(8, context.FrameInput.Events.Count);
        };
        harness.Game.FixedUpdateAction = _ =>
        {
            InputContext input = harness.Game.FixedInput;
            Assert.IsFalse(input.IsKeyPressed(KeyCode.Space));
            Assert.IsTrue(input.IsKeyReleased(KeyCode.Space));
            Assert.AreEqual(1, input.Events.Count);
        };
        harness.Tick(2, 0.5 / 60, (sink, frame) =>
        {
            if (frame == 0)
            {
                sink.OnKeyEvent(KeyCode.Space, true, false);
                sink.OnKeyEvent(KeyCode.W, true, false);
                sink.OnKeyEvent(KeyCode.W, false, false);
                sink.OnMouseMove(10, 20);
                sink.OnMouseButton(MouseButton.Left, true);
                sink.OnMouseMoveRelative(1, 2);
                sink.OnMouseWheel(0, 1);
                sink.OnTextInput('a');
            }
            else
            {
                sink.OnKeyEvent(KeyCode.Space, false, false);
            }
        });
        Assert.HasCount(1, harness.Game.FixedUpdates);
    }

    [TestMethod]
    public void FixedInput_AccumulatesAcrossFramesAndClearsAfterTheStep()
    {
        HostHarness harness = new() { FixedUpdateRate = 60 };
        harness.Game.FixedUpdateAction = time =>
        {
            Assert.AreEqual(1UL, time.FrameCount);
            InputContext input = harness.Game.FixedInput;
            Assert.IsTrue(input.IsKeyPressed(KeyCode.W));
            Assert.IsTrue(input.IsKeyReleased(KeyCode.W));
            Assert.IsFalse(input.IsKeyDown(KeyCode.W));
            Assert.IsTrue(input.IsMouseButtonPressed(MouseButton.Left));
            Assert.AreEqual(new Vector2(104, 201), input.MousePosition);
            Assert.AreEqual(new Vector2(7, 6), input.MouseDelta);
            Assert.AreEqual(new Vector2(3, -4), input.RelativeMouseDelta);
            Assert.AreEqual(new Vector2(1, 2), input.MouseWheelDelta);
            CollectionAssert.AreEqual(new uint[] { 'a', 'b' }, input.TextCharacters.ToArray());
            Assert.AreEqual(11, input.Events.Count);
            Assert.AreEqual((KeyCode.W, true), (input.Events[0].Key, input.Events[0].IsDown));
            Assert.AreEqual((KeyCode.W, false), (input.Events[6].Key, input.Events[6].IsDown));
            Assert.AreEqual(Vector2.Zero, input.Events[7].Delta);
        };
        harness.Game.UpdateAction = (context, time) =>
        {
            if (time.FrameCount == 1)
            {
                Assert.IsFalse(context.FrameInput.IsKeyPressed(KeyCode.W));
                Assert.IsTrue(context.FrameInput.IsKeyReleased(KeyCode.W));
                Assert.AreEqual(new Vector2(4, 1), context.Input.MouseDelta);
                Assert.AreEqual(5, context.FrameInput.Events.Count);
                Assert.IsTrue(context.FixedInput.IsMouseButtonDown(MouseButton.Left));
                Assert.IsFalse(context.FixedInput.IsMouseButtonPressed(MouseButton.Left));
                Assert.AreEqual(0, context.FixedInput.Events.Count);
            }
        };

        harness.Tick(2, 0.5 / 60, (sink, frame) =>
        {
            if (frame == 0)
            {
                sink.OnKeyEvent(KeyCode.W, true, false);
                sink.OnMouseMove(3, 5);
                sink.OnMouseButton(MouseButton.Left, true);
                sink.OnMouseWheel(1, 0);
                sink.OnTextInput('a');
                sink.OnMouseMoveRelative(3, -4);
            }
            else
            {
                sink.OnKeyEvent(KeyCode.W, false, false);
                sink.OnMouseMove(100, 200);
                sink.OnMouseMove(104, 201);
                sink.OnMouseWheel(0, 2);
                sink.OnTextInput('b');
            }
        });
        Assert.HasCount(1, harness.Game.FixedUpdates);
    }

    [TestMethod]
    public void MultipleSteps_OnlyTheFirstSeesTransientsButFrameInputDoesNotChange()
    {
        HostHarness harness = new() { FixedUpdateRate = 60 };
        harness.Game.FixedUpdateAction = _ =>
        {
            SalixContext context = harness.Game.Context;
            InputContext input = context.FixedInput;
            bool first = harness.Game.FixedUpdates.Count == 1;
            Assert.IsTrue(input.IsKeyDown(KeyCode.Space));
            Assert.AreEqual(first, input.IsKeyPressed(KeyCode.Space));
            Assert.AreEqual(new Vector2(1, 2), input.MousePosition);
            Assert.AreEqual(first ? new Vector2(1, 2) : Vector2.Zero, input.MouseDelta);
            Assert.AreEqual(first ? new Vector2(3, 4) : Vector2.Zero, input.RelativeMouseDelta);
            Assert.AreEqual(first ? Vector2.UnitY : Vector2.Zero, input.MouseWheelDelta);
            Assert.AreEqual(first ? 1 : 0, input.TextCharacters.Count);
            Assert.AreEqual(first ? 5 : 0, input.Events.Count);
            Assert.IsTrue(context.Input.IsKeyPressed(KeyCode.Space));
            Assert.AreEqual(5, context.FrameInput.Events.Count);
        };
        harness.Tick(1, 2.0 / 60, (sink, _) =>
        {
            sink.OnKeyEvent(KeyCode.Space, true, false);
            sink.OnMouseMove(1, 2);
            sink.OnMouseMoveRelative(3, 4);
            sink.OnMouseWheel(0, 1);
            sink.OnTextInput('a');
        });
        Assert.HasCount(2, harness.Game.FixedUpdates);
    }

    [TestMethod]
    public void Suspend_ClearsBothWindowsAndPreservesTheFractionalStepUntilResume()
    {
        HostHarness host = new() { FixedUpdateRate = 4 };
        using SalixApplication app = host.Build();
        RecordingGame game = host.Game;
        int pumps = 0;
        host.Platform.Pump = sink =>
        {
            if (++pumps == 1)
            {
                sink.OnTouchDown(7, 5, 6);
                sink.OnKeyEvent(KeyCode.Space, true, false);
                sink.OnMouseButton(MouseButton.Left, true);
                sink.OnMouseWheel(0, 1);
                sink.OnTextInput('a');
            }
            else
            {
                sink.OnKeyEvent(KeyCode.W, true, false);
            }
        };
        game.SuspendAction = game.ResumeAction = () =>
        {
            foreach (InputContext input in new[] { game.FrameInput, game.FixedInput })
            {
                Assert.AreEqual(0, input.PointerContacts.Count);
                Assert.AreEqual(0, input.PointerEvents.Count);
                Assert.IsFalse(input.IsKeyDown(KeyCode.Space));
                Assert.IsFalse(input.IsMouseButtonDown(MouseButton.Left));
                Assert.AreEqual(Vector2.Zero, input.MouseWheelDelta);
                Assert.IsEmpty(input.TextCharacters);
                Assert.AreEqual(0, input.Events.Count);
            }
        };
        game.FixedUpdateAction = _ =>
        {
            Assert.IsTrue(game.FixedInput.IsKeyPressed(KeyCode.W));
            Assert.AreEqual(1, game.FixedInput.Events.Count);
        };

        app.Start(game);
        app.Tick(0.125);
        Assert.IsTrue(game.FixedInput.IsKeyPressed(KeyCode.Space));
        app.Suspend();
        app.Suspend();
        Assert.IsTrue(app.IsSuspended);
        Assert.IsTrue(app.Tick(100));
        Assert.AreEqual(1, pumps);
        app.Resume();
        app.Resume();
        Assert.IsTrue(app.IsRunning);
        app.Tick(0.125);

        Assert.HasCount(1, game.FixedUpdates);
        Assert.HasCount(2, game.Renders);
        Assert.AreEqual(0.25, game.Renders[^1].TotalSeconds);
        Assert.AreEqual(1, host.Journal.Count("game.OnLoad"));
        Assert.AreEqual(1, host.Journal.Count("game.OnSuspend"));
        Assert.AreEqual(1, host.Journal.Count("game.OnResume"));
        host.Journal.AssertOrder("game.OnRender", "game.OnSuspend", "game.OnResume", "game.OnFixedUpdate");
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void Pause_DropsPendingFixedEventsAndFocusLossAlsoClearsHeldKeys(bool minimize)
    {
        HostHarness harness = new() { FixedUpdateRate = 1, UnfocusedMode = UnfocusedThrottleMode.PauseLoop };
        harness.Game.UpdateAction = (context, time) =>
        {
            if (time.FrameCount == 1)
            {
                Assert.AreEqual(minimize, context.FixedInput.IsKeyDown(KeyCode.W));
                Assert.IsFalse(context.FixedInput.IsKeyPressed(KeyCode.W));
                Assert.IsEmpty(context.FixedInput.TextCharacters);
                Assert.AreEqual(Vector2.Zero, context.FixedInput.MouseWheelDelta);
                Assert.AreEqual(0, context.FixedInput.Events.Count);
            }
        };
        harness.Run(3, (sink, frame) =>
        {
            harness.Platform.Window.IsMinimized = minimize && frame == 1;
            harness.Platform.Window.IsFocused = minimize || frame != 1;
            if (frame == 0)
            {
                sink.OnKeyEvent(KeyCode.W, true, false);
                sink.OnTextInput('a');
            }
            else if (frame == 1)
            {
                if (!minimize)
                {
                    sink.OnWindowFocusChanged(false);
                }

                sink.OnMouseWheel(0, 1);
            }
        });
        Assert.HasCount(2, harness.Game.Updates);
    }
}
