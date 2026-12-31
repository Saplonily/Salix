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
