using System.Numerics;

namespace Salix.Tests;

[TestClass]
public sealed class InputTests
{
    private readonly record struct KeyFrame(bool Down, bool Pressed, bool Released);

    private readonly record struct ButtonFrame(bool Down, bool Pressed, bool Released);

    [TestMethod]
    public void Keys_ReportDownPressedAndReleasedPerFrame()
    {
        HostHarness harness = new();
        List<KeyFrame> frames = [];

        harness.Game.UpdateAction = (context, _) => frames.Add(
            new KeyFrame(
                context.Input.IsKeyDown(KeyCode.Space),
                context.Input.IsKeyPressed(KeyCode.Space),
                context.Input.IsKeyReleased(KeyCode.Space)));

        harness.Run(3, (sink, frame) =>
        {
            if (frame == 0)
            {
                sink.OnKeyEvent(KeyCode.Space, true, false);
            }

            if (frame == 2)
            {
                sink.OnKeyEvent(KeyCode.Space, false, false);
            }
        });

        Assert.AreEqual(new KeyFrame(true, true, false), frames[0]);
        Assert.AreEqual(new KeyFrame(true, false, false), frames[1]);
        Assert.AreEqual(new KeyFrame(false, false, true), frames[2]);
    }

    [TestMethod]
    public void Keys_QuickTapWithinOneFrameReportsBothTransitions()
    {
        HostHarness harness = new();
        List<KeyFrame> frames = [];

        harness.Game.UpdateAction = (context, _) => frames.Add(
            new KeyFrame(
                context.Input.IsKeyDown(KeyCode.Space),
                context.Input.IsKeyPressed(KeyCode.Space),
                context.Input.IsKeyReleased(KeyCode.Space)));

        harness.Run(2, (sink, frame) =>
        {
            if (frame == 0)
            {
                sink.OnKeyEvent(KeyCode.Space, true, false);
                sink.OnKeyEvent(KeyCode.Space, false, false);
            }
        });

        Assert.AreEqual(new KeyFrame(false, true, true), frames[0]);
        Assert.AreEqual(new KeyFrame(false, false, false), frames[1]);
    }

    [TestMethod]
    public void Keys_AutoRepeatDoesNotReportAnotherPress()
    {
        HostHarness harness = new();
        List<KeyFrame> frames = [];

        harness.Game.UpdateAction = (context, _) => frames.Add(
            new KeyFrame(
                context.Input.IsKeyDown(KeyCode.Space),
                context.Input.IsKeyPressed(KeyCode.Space),
                context.Input.IsKeyReleased(KeyCode.Space)));

        harness.Run(2, (sink, frame) => sink.OnKeyEvent(KeyCode.Space, true, isRepeat: frame == 1));

        Assert.AreEqual(new KeyFrame(true, true, false), frames[0]);
        Assert.AreEqual(new KeyFrame(true, false, false), frames[1]);
    }

    [TestMethod]
    public void ModifierKeys_ReportGenericShiftWhileEitherSideIsHeld()
    {
        HostHarness harness = new();
        List<KeyFrame> frames = [];

        harness.Game.UpdateAction = (context, _) => frames.Add(
            new KeyFrame(
                context.Input.IsKeyDown(KeyCode.Shift),
                context.Input.IsKeyPressed(KeyCode.Shift),
                context.Input.IsKeyReleased(KeyCode.Shift)));

        harness.Run(4, (sink, frame) =>
        {
            switch (frame)
            {
            case 0:
                sink.OnKeyEvent(KeyCode.LeftShift, true, false);
                break;
            case 1:
                sink.OnKeyEvent(KeyCode.RightShift, true, false);
                break;
            case 2:
                sink.OnKeyEvent(KeyCode.LeftShift, false, false);
                break;
            case 3:
                sink.OnKeyEvent(KeyCode.RightShift, false, false);
                break;
            }
        });

        Assert.AreEqual(new KeyFrame(true, true, false), frames[0], "The left shift key must make the generic Shift modifier down.");
        Assert.AreEqual(new KeyFrame(true, false, false), frames[1], "Pressing the other side must not report a second press.");
        Assert.AreEqual(new KeyFrame(true, false, false), frames[2], "Shift must stay down while the right side is still held.");
        Assert.AreEqual(new KeyFrame(false, false, true), frames[3], "Releasing the last shift side must release the generic modifier.");
    }

    [TestMethod]
    public void ModifierKeys_ReportModifiersFromASingleControlOrAltSide()
    {
        HostHarness harness = new();
        List<(bool Control, bool Alt)> frames = [];

        harness.Game.UpdateAction = (context, _) => frames.Add(
            (context.Input.IsKeyDown(KeyCode.Control), context.Input.IsKeyDown(KeyCode.Alt)));

        harness.Run(2, (sink, frame) =>
        {
            if (frame == 0)
            {
                sink.OnKeyEvent(KeyCode.LeftControl, true, false);
                sink.OnKeyEvent(KeyCode.RightAlt, true, false);
            }
        });

        Assert.AreEqual((true, true), frames[0]);
        Assert.AreEqual((true, true), frames[1]);
    }

    [TestMethod]
    public void MouseButtons_ReportDownPressedAndReleasedPerFrame()
    {
        HostHarness harness = new();
        List<ButtonFrame> frames = [];

        harness.Game.UpdateAction = (context, _) => frames.Add(
            new ButtonFrame(
                context.Input.IsMouseButtonDown(MouseButton.Left),
                context.Input.IsMouseButtonPressed(MouseButton.Left),
                context.Input.IsMouseButtonReleased(MouseButton.Left)));

        harness.Run(3, (sink, frame) =>
        {
            if (frame == 0)
            {
                sink.OnMouseButton(MouseButton.Left, true);
            }

            if (frame == 2)
            {
                sink.OnMouseButton(MouseButton.Left, false);
            }
        });

        Assert.AreEqual(new ButtonFrame(true, true, false), frames[0]);
        Assert.AreEqual(new ButtonFrame(true, false, false), frames[1]);
        Assert.AreEqual(new ButtonFrame(false, false, true), frames[2]);
    }

    [TestMethod]
    public void MousePosition_ReportsPositionAndPerFrameDelta()
    {
        HostHarness harness = new();
        List<(Vector2 Position, Vector2 Delta)> frames = [];

        harness.Game.UpdateAction = (context, _) => frames.Add((context.Input.MousePosition, context.Input.MouseDelta));

        harness.Run(3, (sink, frame) =>
        {
            switch (frame)
            {
            case 0:
                sink.OnMouseMove(10.0f, 20.0f);
                break;
            case 2:
                sink.OnMouseMove(4.0f, 8.0f);
                break;
            }
        });

        Assert.AreEqual((new Vector2(10.0f, 20.0f), new Vector2(10.0f, 20.0f)), frames[0]);
        Assert.AreEqual((new Vector2(10.0f, 20.0f), Vector2.Zero), frames[1]);
        Assert.AreEqual((new Vector2(4.0f, 8.0f), new Vector2(-6.0f, -12.0f)), frames[2]);
    }

    [TestMethod]
    public void CapturedMouseMotion_AccumulatesWithoutMovingTheMenuPointer()
    {
        HostHarness harness = new();
        List<(Vector2 Position, Vector2 Relative)> frames = [];
        harness.Game.UpdateAction = (context, _) => frames.Add((context.Input.MousePosition, context.Input.RelativeMouseDelta));

        harness.Run(2, (sink, frame) =>
        {
            if (frame == 0)
            {
                sink.OnMouseMove(21, 35);
                sink.OnMouseMoveRelative(12, -4);
                sink.OnMouseMoveRelative(-3, -2);
            }
        });

        Assert.AreEqual((new Vector2(21, 35), new Vector2(9, -6)), frames[0]);
        Assert.AreEqual((new Vector2(21, 35), Vector2.Zero), frames[1]);
    }

    [TestMethod]
    public void AbsolutePositionAfterCapture_ReanchorsWithoutAnArtificialJump()
    {
        HostHarness harness = new();
        List<(Vector2 Position, Vector2 Delta)> frames = [];
        harness.Game.UpdateAction = (context, _) => frames.Add((context.Input.MousePosition, context.Input.MouseDelta));

        harness.Run(3, (sink, frame) =>
        {
            switch (frame)
            {
            case 0:
                sink.OnMouseMove(10, 20);
                sink.OnMouseMoveRelative(8, -4);
                break;
            case 1:
                sink.OnMouseMove(300, 400);
                break;
            case 2:
                sink.OnMouseMove(304, 398);
                break;
            }
        });

        Assert.AreEqual((new Vector2(300, 400), Vector2.Zero), frames[1]);
        Assert.AreEqual((new Vector2(304, 398), new Vector2(4, -2)), frames[2]);
    }

    [TestMethod]
    public void FocusLoss_ClearsHeldInputEvenIfFocusReturnsInTheSamePump()
    {
        HostHarness harness = new();
        harness.Game.UpdateAction = (context, _) =>
        {
            Assert.IsFalse(context.Input.IsKeyDown(KeyCode.W));
            Assert.IsFalse(context.Input.IsKeyPressed(KeyCode.W));
            Assert.IsFalse(context.Input.IsMouseButtonDown(MouseButton.Left));
            Assert.IsFalse(context.Input.IsMouseButtonPressed(MouseButton.Left));
            Assert.AreEqual(Vector2.Zero, context.Input.RelativeMouseDelta);
        };

        harness.Run(1, (sink, _) =>
        {
            sink.OnKeyEvent(KeyCode.W, true, false);
            sink.OnMouseButton(MouseButton.Left, true);
            sink.OnMouseMoveRelative(4, 5);
            sink.OnWindowFocusChanged(false);
            sink.OnWindowFocusChanged(true);
        });
    }

    [TestMethod]
    public void MouseWheel_AccumulatesWithinAFrameAndResetsNextFrame()
    {
        HostHarness harness = new();
        List<Vector2> frames = [];

        harness.Game.UpdateAction = (context, _) => frames.Add(context.Input.MouseWheelDelta);

        harness.Run(2, (sink, frame) =>
        {
            if (frame == 0)
            {
                sink.OnMouseWheel(0.0f, 120.0f);
                sink.OnMouseWheel(0.0f, 120.0f);
                sink.OnMouseWheel(1.0f, 0.0f);
            }
        });

        Assert.AreEqual(new Vector2(1.0f, 240.0f), frames[0]);
        Assert.AreEqual(Vector2.Zero, frames[1]);
    }

    [TestMethod]
    public void TextInput_AccumulatesCodePointsWithinAFrameAndResetsNextFrame()
    {
        HostHarness harness = new();
        List<uint[]> frames = [];

        harness.Game.UpdateAction = (context, _) => frames.Add([.. context.Input.TextCharacters]);

        harness.Run(2, (sink, frame) =>
        {
            if (frame == 0)
            {
                sink.OnTextInput('a');
                sink.OnTextInput('é');
                sink.OnTextInput(0x1F600);
            }
        });

        CollectionAssert.AreEqual(new uint[] { 'a', 'é', 0x1F600 }, frames[0]);
        Assert.IsEmpty(frames[1]);
    }

    [TestMethod]
    public void KeyPress_IsVisibleToEveryFixedStepUpdateAndRenderOfItsFrame()
    {
        HostHarness harness = new() { FixedUpdateRate = 120.0, MaximumFixedStepsPerFrame = 2 };
        List<(string Stage, bool Down, bool Pressed)> observations = [];

        void Observe(string stage, Input input)
            => observations.Add((stage, input.IsKeyDown(KeyCode.Space), input.IsKeyPressed(KeyCode.Space)));

        harness.Game.FixedUpdateAction = _ => Observe("FixedUpdate", harness.Game.Context!.Input);
        harness.Game.UpdateAction = (context, _) => Observe("Update", context.Input);
        harness.Game.RenderAction = (context, _) => Observe("Render", context.Input);

        harness.Run(2, (sink, frame) =>
        {
            if (frame == 0)
            {
                sink.OnKeyEvent(KeyCode.Space, true, false);
            }

            Thread.Sleep(40);
        });

        CollectionAssert.AreEqual(
            new[]
            {
                ("FixedUpdate", true, true), ("FixedUpdate", true, true), ("Update", true, true), ("Render", true, true),
                ("FixedUpdate", true, false), ("FixedUpdate", true, false), ("Update", true, false), ("Render", true, false)
            },
            observations);
    }

    [TestMethod]
    public void Input_WhenGameplayResumesRetainsHeldKeysButNotPausedFrameEvents()
    {
        HostHarness harness = new();
        harness.Game.UpdateAction = (context, _) =>
        {
            Assert.IsTrue(context.Input.IsKeyDown(KeyCode.Space));
            Assert.IsFalse(context.Input.IsKeyPressed(KeyCode.Space));
            Assert.AreEqual(Vector2.Zero, context.Input.MouseWheelDelta);
            Assert.IsEmpty(context.Input.TextCharacters);
        };

        harness.Run(2, (sink, frame) =>
        {
            harness.Platform.Window.IsMinimized = frame == 0;
            if (frame == 0)
            {
                sink.OnKeyEvent(KeyCode.Space, true, false);
                sink.OnMouseWheel(0.0f, 120.0f);
                sink.OnTextInput('a');
            }
        });

        Assert.HasCount(1, harness.Game.Updates);
    }
}
