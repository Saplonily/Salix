using System.Drawing;
using System.Numerics;
using Salix.Actions;

namespace Salix.Sample.Skytrail;

internal sealed class TrailControls : InputActions
{
    private const float StickTravel = 25;
    private const float DeadZone = 0.22f;
    private enum TouchSlot { Stick, Jump }
    private readonly PointerTracker<TouchSlot> _touch = new();

    public AxisAction Move { get; }
    public ButtonAction Jump { get; }
    public ButtonAction Pause { get; }
    public ButtonAction Return { get; }
    public Vector2 StickOffset { get; private set; }
    public int TouchMoveDirection => MathF.Abs(StickOffset.X) > StickTravel * DeadZone ? MathF.Sign(StickOffset.X) : 0;
    public bool TouchJumpPressed { get; private set; }
    public bool TouchJumpHeld => _touch.IsOccupied(TouchSlot.Jump);

    public TrailControls()
    {
        Move = Add(new AxisAction(new DirectionalAxis
        {
            Negative = [KeyCode.Left, KeyCode.A],
            Positive = [KeyCode.Right, KeyCode.D]
        }));
        Jump = Add(new ButtonAction(KeyCode.Space, KeyCode.Up, KeyCode.W)
        {
            Behavior = ButtonBehavior.Retrigger
        });
        Pause = Add(new ButtonAction(KeyCode.P));
        Return = Add(new ButtonAction(KeyCode.C));
    }

    public void Update(InputContext input, TouchControlLayout layout)
    {
        base.Update(input);
        StickOffset = Vector2.Zero;
        TouchJumpPressed = false;

        if (layout.Scale == 0)
        {
            _touch.Reset();
            return;
        }

        bool jumpStarted = false;
        foreach (var change in _touch.Process(input))
        {
            if (change.TryGetPress(out var press))
            {
                if (!press.Pointer.IsTouch) continue;
                if (layout.ContainsStick(press.Position)) press.TryCapture(TouchSlot.Stick);
                else if (layout.ContainsJump(press.Position) && press.TryCapture(TouchSlot.Jump)) jumpStarted = true;
            }
            else if (change.TryGetTracked(out var pointer) && pointer.Slot == TouchSlot.Jump && (pointer.Released || pointer.Canceled))
            {
                TouchJumpPressed |= jumpStarted && pointer.Released;
                jumpStarted = false;
            }
        }

        TouchJumpPressed |= jumpStarted;
        if (_touch.TryGetActive(TouchSlot.Stick, out var stick))
        {
            Vector2 offset = (stick.Position - layout.StickCenter) / layout.Scale;
            StickOffset = offset * (StickTravel / MathF.Max(StickTravel, offset.Length()));
        }
    }
}

internal readonly struct TouchControlLayout
{
    public const float StickRadius = 40;
    public const float JumpRadius = 34;
    private const float Inset = 12;

    public float Scale { get; }
    public Vector2 StickCenter { get; }
    public Vector2 JumpCenter { get; }

    public TouchControlLayout(Rectangle safeArea, Rectangle viewport)
    {
        Scale = viewport.Height / (float)Trail.ViewHeight;
        float y = viewport.Bottom - (StickRadius + Inset) * Scale;
        StickCenter = new(safeArea.Left + (StickRadius + Inset) * Scale, y);
        JumpCenter = new(safeArea.Right - (JumpRadius + Inset) * Scale, y);
    }

    public bool ContainsStick(Vector2 point) => Contains(point, StickCenter, StickRadius);
    public bool ContainsJump(Vector2 point) => Contains(point, JumpCenter, JumpRadius);

    private bool Contains(Vector2 point, Vector2 center, float radius)
        => Vector2.DistanceSquared(point, center) <= (radius * Scale) * (radius * Scale);
}
