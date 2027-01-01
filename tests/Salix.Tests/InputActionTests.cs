using System.Collections.Immutable;
using System.Numerics;
using Salix.Actions;

namespace Salix.Tests;

[TestClass]
public sealed class InputActionTests
{
    [TestMethod]
    public void Buttons_PreserveQuickTapsAndInterleavedEventsInWindowOrder()
    {
        InputActions controls = new();
        var jump = controls.Add(new ButtonAction(KeyCode.Space));
        var confirm = controls.Add(new ButtonAction(KeyCode.Space, MouseButton.Left));
        HostHarness host = new();
        host.Game.UpdateAction = (context, time) =>
        {
            controls.Update(context.FrameInput);
            if (time.FrameCount == 1)
            {
                Assert.IsTrue(jump.Down);
                Assert.IsFalse(jump.Pressed || jump.Released);
                Assert.IsTrue(controls.Events.IsEmpty);
                return;
            }
            Assert.IsTrue(jump.Down && jump.Pressed && jump.Released);
            Assert.AreEqual((2, 1), (jump.PressCount, jump.ReleaseCount));
            Assert.AreEqual((2, 1), (confirm.PressCount, confirm.ReleaseCount));
            var actual = controls.Events.ToArray().Select(e => (e.Action, e.Kind, e.SourceEventIndex)).ToArray();
            (InputAction, ActionEventKind, int)[] expected =
            [
                (jump, ActionEventKind.Pressed, 0), (confirm, ActionEventKind.Pressed, 0),
                (jump, ActionEventKind.Released, 4), (confirm, ActionEventKind.Released, 5),
                (jump, ActionEventKind.Pressed, 6), (confirm, ActionEventKind.Pressed, 6)
            ];
            CollectionAssert.AreEqual(expected, actual);
        };
        host.Run(2, (sink, frame) =>
        {
            if (frame != 0) return;
            sink.OnKeyEvent(KeyCode.Space, true, false);
            sink.OnKeyEvent(KeyCode.Space, true, true);
            sink.OnMouseMove(4, 5);
            sink.OnMouseButton(MouseButton.Left, true);
            sink.OnKeyEvent(KeyCode.Space, false, false);
            sink.OnMouseButton(MouseButton.Left, false);
            sink.OnKeyEvent(KeyCode.Space, true, false);
        });
    }

    [TestMethod]
    [DataRow(ButtonBehavior.Combined, 1, 1)]
    [DataRow(ButtonBehavior.Independent, 2, 2)]
    [DataRow(ButtonBehavior.Retrigger, 2, 1)]
    public void ButtonBehavior_ControlsWhichBindingEdgesReachTheAction(ButtonBehavior behavior, int presses, int releases)
    {
        InputActions controls = new();
        var jump = controls.Add(new ButtonAction(KeyCode.Space, KeyCode.W) { Behavior = behavior });
        HostHarness host = new();
        host.Game.UpdateAction = (context, _) => controls.Update(context.FrameInput);
        host.Run(1, (sink, _) =>
        {
            sink.OnKeyEvent(KeyCode.Space, true, false);
            sink.OnKeyEvent(KeyCode.W, true, false);
            sink.OnKeyEvent(KeyCode.Space, false, false);
            sink.OnKeyEvent(KeyCode.W, false, false);
        });
        Assert.AreEqual((presses, releases, false), (jump.PressCount, jump.ReleaseCount, jump.Down));
        if (behavior == ButtonBehavior.Independent)
        {
            Assert.IsTrue(controls.Events[2].Down);
        }
        Assert.IsFalse(controls.Events[^1].Down);
    }

    [TestMethod]
    [DataRow(ButtonBehavior.Combined)]
    [DataRow(ButtonBehavior.Independent)]
    [DataRow(ButtonBehavior.Retrigger)]
    public void MouseCancel_PreservesRealEdgesAndOtherHeldBindings(ButtonBehavior behavior)
    {
        InputActions controls = new();
        var action = controls.Add(new ButtonAction(MouseButton.Left, KeyCode.Space) { Behavior = behavior });
        HostHarness host = new();
        host.Game.UpdateAction = (context, time) =>
        {
            controls.Update(context.FrameInput);
            if (time.FrameCount == 0)
            {
                Assert.AreEqual((2, 1, false), (action.PressCount, action.ReleaseCount, action.Down));
                var events = controls.Events.ToArray().Select(e => (e.Kind, e.SourceEventIndex)).ToArray();
                CollectionAssert.AreEqual(new[]
                {
                    (ActionEventKind.Pressed, 0), (ActionEventKind.Pressed, 2), (ActionEventKind.Released, 3)
                }, events);
            }
            else if (time.FrameCount == 1)
            {
                Assert.IsTrue(action.Down);
                Assert.IsFalse(action.Released);
            }
            else Assert.AreEqual((0, 1, false), (action.PressCount, action.ReleaseCount, action.Down));
        };
        host.Run(3, (sink, frame) =>
        {
            if (frame == 0)
            {
                sink.OnMouseButton(MouseButton.Left, true);
                sink.OnMouseButtonCancel(MouseButton.Left);
                sink.OnMouseButton(MouseButton.Left, true);
                sink.OnMouseButton(MouseButton.Left, false);
            }
            else if (frame == 1)
            {
                sink.OnKeyEvent(KeyCode.Space, true, false);
                sink.OnMouseButton(MouseButton.Left, true);
                sink.OnMouseButtonCancel(MouseButton.Left);
            }
            else sink.OnKeyEvent(KeyCode.Space, false, false);
        });
    }

    [TestMethod]
    public void FixedMouseCancel_UpdatesValuesWithoutTriggeringChordsThresholdsOrShortcuts()
    {
        InputActions controls = new();
        var x = new DirectionalAxis(MouseButton.Left, KeyCode.D) { Overlap = OverlapBehavior.TakeOlder };
        var axis = controls.Add(new AxisAction(x));
        var stick = controls.Add(new StickAction(new DirectionalStick(x, new DirectionalAxis())));
        var chord = controls.Add(new ButtonAction(new ChordBinding(KeyCode.Control, MouseButton.Left)));
        var right = controls.Add(new ButtonAction(new ThresholdBinding(x)));
        var shortcut = controls.Add(new ButtonAction(new ShortcutBinding(KeyCode.Control, new ThresholdBinding(x))));
        HostHarness host = new() { FixedUpdateRate = 8 };
        host.Game.FixedUpdateAction = _ =>
        {
            controls.Update(host.Game.FixedInput);
            if (host.Game.FixedUpdates.Count == 1) Assert.IsTrue(chord.Down);
            else if (host.Game.FixedUpdates.Count == 2)
            {
                Assert.IsFalse(chord.Down || chord.Released);
                Assert.IsTrue(right.Down && !right.Pressed);
                Assert.IsFalse(shortcut.Down);
                Assert.AreEqual((-1, 1), (axis.PreviousDirection, axis.Direction));
                Assert.IsFalse(axis.PressedPositive || axis.PressedNegative);
                Assert.AreEqual(Vector2.UnitX, stick.Value);
                var events = controls.Events.ToArray().Select(e => (e.Action, e.Kind, e.SourceEventIndex)).ToArray();
                (InputAction, ActionEventKind, int)[] expected =
                [
                    (axis, ActionEventKind.ValueChanged, 0), (stick, ActionEventKind.ValueChanged, 0)
                ];
                CollectionAssert.AreEqual(expected, events);
            }
            else Assert.IsTrue(shortcut.Pressed && axis.PressedPositive);
        };
        host.Tick(3, 0.125, (sink, frame) =>
        {
            if (frame == 0)
            {
                sink.OnKeyEvent(KeyCode.Control, true, false);
                sink.OnMouseButton(MouseButton.Left, true);
                sink.OnKeyEvent(KeyCode.D, true, false);
            }
            else if (frame == 1) sink.OnMouseButtonCancel(MouseButton.Left);
            else
            {
                sink.OnKeyEvent(KeyCode.D, false, false);
                sink.OnKeyEvent(KeyCode.D, true, false);
            }
        });
    }

    [TestMethod]
    public void Shortcut_RequiresFreshPrimaryAfterModifiersAndAdvancesEvenWhenAnotherChildWins()
    {
        InputActions controls = new();
        var shortcut = new ShortcutBinding(KeyCode.Control, KeyCode.S);
        var save = controls.Add(new ButtonAction(shortcut));
        var chord = controls.Add(new ButtonAction(new ChordBinding(KeyCode.Control, KeyCode.S)));
        var combined = controls.Add(new ButtonAction(new AnyBinding(KeyCode.A, shortcut)));
        HostHarness host = new();
        host.Game.UpdateAction = (context, _) => controls.Update(context.FrameInput);
        host.Run(1, (sink, _) =>
        {
            sink.OnKeyEvent(KeyCode.S, true, false);
            sink.OnKeyEvent(KeyCode.LeftControl, true, false);
            sink.OnKeyEvent(KeyCode.S, false, false);
            sink.OnKeyEvent(KeyCode.A, true, false);
            sink.OnKeyEvent(KeyCode.S, true, false);
            sink.OnKeyEvent(KeyCode.A, false, false);
            sink.OnKeyEvent(KeyCode.LeftControl, false, false);
            sink.OnKeyEvent(KeyCode.LeftControl, true, false);
        });
        Assert.AreEqual((1, 1, false), (save.PressCount, save.ReleaseCount, save.Down));
        Assert.AreEqual((3, 2, true), (chord.PressCount, chord.ReleaseCount, chord.Down));
        var releases = controls.Events.ToArray().Where(e => e.Action == combined && e.Kind == ActionEventKind.Released);
        Assert.AreEqual(6, releases.Single().SourceEventIndex);
    }

    [TestMethod]
    public void RebindingAndSkippedUpdates_SynchronizeHeldStateWithoutSyntheticEvents()
    {
        InputActions controls = new();
        var action = controls.Add(new ButtonAction(KeyCode.J));
        HostHarness host = new();
        host.Game.UpdateAction = (context, time) =>
        {
            if (time.FrameCount == 2) return;
            controls.Update(context.FrameInput);
            Assert.AreEqual(time.FrameCount == 4 ? 1 : 0, controls.Events.Length);
            Assert.AreEqual(time.FrameCount is 1 or 4, action.Down);
            if (time.FrameCount == 0)
            {
                action.SetBindings(KeyCode.Z);
            }
        };
        host.Run(6, (sink, frame) =>
        {
            if (frame == 0) sink.OnKeyEvent(KeyCode.Z, true, false);
            if (frame == 2) sink.OnKeyEvent(KeyCode.Z, false, false);
            if (frame == 4) sink.OnKeyEvent(KeyCode.Z, true, false);
            if (frame == 5) sink.OnWindowFocusChanged(false);
        });
    }

    [TestMethod]
    public void FixedWindow_AccumulatesEventsAndDoesNotRepeatThemOnCatchUpSteps()
    {
        InputActions controls = new();
        var action = controls.Add(new ButtonAction(KeyCode.Space));
        HostHarness host = new() { FixedUpdateRate = 60 };
        List<int> presses = [];
        host.Game.FixedUpdateAction = _ =>
        {
            controls.Update(host.Game.FixedInput);
            presses.Add(action.PressCount);
            Assert.IsTrue(action.Down);
        };
        host.Tick(1, 2.0 / 60, (sink, _) =>
        {
            sink.OnKeyEvent(KeyCode.Space, true, false);
            sink.OnKeyEvent(KeyCode.Space, false, false);
            sink.OnKeyEvent(KeyCode.Space, true, false);
        });
        CollectionAssert.AreEqual(new[] { 2, 0 }, presses);
    }

    [TestMethod]
    public void Overlap_UsesOrderedActivationsAndTheDeclaredGrouping()
    {
        InputActions controls = new();
        AxisAction Bind(OverlapBehavior mode, bool grouped = false) => controls.Add(new AxisAction(new DirectionalAxis
        {
            Negative = grouped ? [new AnyBinding(KeyCode.A, KeyCode.Left)] : [KeyCode.A, KeyCode.Left],
            Positive = [KeyCode.D],
            Overlap = mode
        }));
        var cancel = Bind(OverlapBehavior.CancelOut);
        var older = Bind(OverlapBehavior.TakeOlder);
        var newer = Bind(OverlapBehavior.TakeNewer);
        var grouped = Bind(OverlapBehavior.TakeNewer, true);
        HostHarness host = new();
        host.Game.UpdateAction = (context, time) =>
        {
            controls.Update(context.FrameInput);
            Assert.AreEqual((0, -1, 1), (cancel.Direction, older.Direction, grouped.Direction));
            if (time.FrameCount == 0)
            {
                Assert.IsTrue(newer.PressedPositive && newer.PressedNegative);
                var changes = controls.Events.ToArray().Where(e => e.Action == newer).Select(e => e.AxisValue).ToArray();
                CollectionAssert.AreEqual(new float[] { -1, 1, -1 }, changes);
            }
            else
            {
                Assert.AreEqual(-1, newer.PreviousDirection);
                Assert.AreEqual(1, newer.Direction);
            }
        };
        host.Run(2, (sink, frame) =>
        {
            if (frame == 0)
            {
                sink.OnKeyEvent(KeyCode.A, true, false);
                sink.OnKeyEvent(KeyCode.D, true, false);
                sink.OnKeyEvent(KeyCode.Left, true, false);
                sink.OnKeyEvent(KeyCode.D, true, true);
            }
            else sink.OnKeyEvent(KeyCode.Left, false, false);
        });
    }

    [TestMethod]
    public void AxisResolution_ReleaseRestoresOriginalPriorityAndRebindingDoesNotChangeOtherUsers()
    {
        ImmutableArray<AxisBinding> bindings =
        [
            new DirectionalAxis(KeyCode.A, KeyCode.D) { Overlap = OverlapBehavior.TakeNewer },
            new DirectionalAxis(KeyCode.Left, KeyCode.Right)
        ];
        InputActions controls = new();
        var last = controls.Add(new AxisAction(bindings));
        var first = controls.Add(new AxisAction(bindings) { Resolution = InputResolution.FirstActive });
        var sum = controls.Add(new AxisAction(bindings) { Resolution = InputResolution.Sum });
        var left = controls.Add(new ButtonAction(new ThresholdBinding(bindings[0], -0.5f)));
        HostHarness host = new();
        host.Game.UpdateAction = (context, time) =>
        {
            controls.Update(context.FrameInput);
            if (time.FrameCount == 0)
            {
                Assert.AreEqual((1, -1, 0), (last.Direction, first.Direction, sum.Direction));
                Assert.AreEqual((2, 1), (left.PressCount, left.ReleaseCount));
                first.SetBindings();
            }
            else
            {
                Assert.AreEqual((1, 0, 0), (last.Direction, first.Direction, sum.Direction));
                Assert.IsTrue(controls.Events.IsEmpty);
            }
        };
        host.Run(2, (sink, frame) =>
        {
            if (frame != 0) return;
            sink.OnKeyEvent(KeyCode.A, true, false);
            sink.OnKeyEvent(KeyCode.Right, true, false);
            sink.OnKeyEvent(KeyCode.D, true, false);
            sink.OnKeyEvent(KeyCode.D, false, false);
        });
    }

    [TestMethod]
    public void DirectionPriority_SurvivesAnIdleWindowAndFallsBackOnRelease()
    {
        InputActions controls = new();
        var older = controls.Add(new AxisAction(new DirectionalAxis(KeyCode.A, KeyCode.D)
        {
            Overlap = OverlapBehavior.TakeOlder
        }));
        var newer = controls.Add(new AxisAction(new DirectionalAxis(KeyCode.A, KeyCode.D)
        {
            Overlap = OverlapBehavior.TakeNewer
        }));
        HostHarness host = new();
        host.Game.UpdateAction = (context, time) =>
        {
            controls.Update(context.FrameInput);
            Assert.AreEqual(1, older.Direction);
            Assert.AreEqual(time.FrameCount == 2 ? 1 : -1, newer.Direction);
            if (time.FrameCount == 1) Assert.IsTrue(controls.Events.IsEmpty);
        };
        host.Run(3, (sink, frame) =>
        {
            if (frame == 0)
            {
                sink.OnKeyEvent(KeyCode.D, true, false);
                sink.OnKeyEvent(KeyCode.A, true, false);
            }
            if (frame == 2) sink.OnKeyEvent(KeyCode.A, false, false);
        });
    }

    [TestMethod]
    public void Sticks_SelectWholeOrPerAxisBeforeClampingMagnitude()
    {
        InputActions controls = new();
        var keys = new DirectionalStick(new DirectionalAxis(KeyCode.A, KeyCode.D), new DirectionalAxis(KeyCode.W, KeyCode.S));
        var arrows = new DirectionalStick(new DirectionalAxis(KeyCode.Left, KeyCode.Right), new DirectionalAxis(KeyCode.Up, KeyCode.Down));
        var whole = controls.Add(new StickAction(keys, arrows));
        var strongest = controls.Add(new StickAction(keys, arrows) { Resolution = InputResolution.Strongest });
        var perAxis = controls.Add(new StickAction(keys, arrows) { Scope = StickResolution.PerAxis, ClampMagnitude = false });
        var sum = controls.Add(new StickAction(keys, arrows) { Resolution = InputResolution.Sum });
        HostHarness host = new();
        host.Game.UpdateAction = (context, _) => controls.Update(context.FrameInput);
        host.Run(1, (sink, _) =>
        {
            sink.OnKeyEvent(KeyCode.D, true, false);
            sink.OnKeyEvent(KeyCode.W, true, false);
            sink.OnKeyEvent(KeyCode.Down, true, false);
        });
        Assert.AreEqual(Vector2.UnitY, whole.Value);
        Assert.AreEqual(new Vector2(1, 1), perAxis.Value);
        Assert.AreEqual(Vector2.Normalize(new Vector2(1, -1)), strongest.Value);
        Assert.AreEqual(Vector2.UnitX, sum.Value);
        Assert.AreEqual(Vector2.UnitX, controls.Events[0].StickValue);
    }

    [TestMethod]
    public void SharedBinding_PreservesSeparateShortcutHistoryAcrossControls()
    {
        var binding = new ShortcutBinding(KeyCode.Control, KeyCode.S);
        InputActions one = new(), two = new();
        var save = one.Add(new ButtonAction(binding));
        var other = two.Add(new ButtonAction(binding));
        Assert.ThrowsExactly<InvalidOperationException>(() => two.Add(save));
        HostHarness host = new();
        host.Game.UpdateAction = (context, time) =>
        {
            one.Update(context.FrameInput);
            if (time.FrameCount == 1) two.Update(context.FrameInput);
        };
        host.Run(2, (sink, frame) =>
        {
            if (frame != 0) return;
            sink.OnKeyEvent(KeyCode.Control, true, false);
            sink.OnKeyEvent(KeyCode.S, true, false);
        });
        Assert.IsTrue(save.Down);
        Assert.IsFalse(other.Down);
    }

    [TestMethod]
    public void Timing_ConsumersBufferIndependentlyAndRepeatAfterDelay()
    {
        InputBuffer one = new(0.125f), two = new(0.25f);
        one.Update(true, 0);
        two.Update(true, 0);
        Assert.IsTrue(one.Consume());
        Assert.IsFalse(one.Consume());
        two.Update(false, 0.125f);
        Assert.IsTrue(two.Buffered);
        two.Update(false, 0.125f);
        Assert.IsFalse(two.Consume());

        InputRepeat repeat = new(0.5f, 0.125f);
        Assert.IsTrue(repeat.Update(true, 0));
        Assert.IsFalse(repeat.Update(true, 0.25f));
        Assert.IsTrue(repeat.Update(true, 0.25f));
        Assert.IsTrue(repeat.Update(true, 0.125f));
        Assert.IsFalse(repeat.Update(false, 0));
        Assert.IsTrue(repeat.Update(true, 0));
    }
}
