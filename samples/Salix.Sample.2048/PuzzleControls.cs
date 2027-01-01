using System.Numerics;
using Salix.Actions;

namespace Salix.Sample2048;

internal sealed class PuzzleControls : InputActions
{
    private const float SwipeDistance = 24;
    private readonly PointerTracker<PointerType> _pointers = new();

    public bool Activated { get; private set; }
    public MoveDirection? Direction { get; private set; }
    public bool ButtonHeld { get; private set; }
    public bool ButtonHovered { get; private set; }
    public ButtonAction Exit { get; }
    public ButtonAction Confirm { get; }
    public ButtonAction Restart { get; }
    public ButtonAction Left { get; }
    public ButtonAction Right { get; }
    public ButtonAction Up { get; }
    public ButtonAction Down { get; }

    public PuzzleControls()
    {
        Exit = Add(new ButtonAction(KeyCode.Escape));
        Confirm = Add(new ButtonAction(KeyCode.Enter, KeyCode.Space) { Behavior = ButtonBehavior.Independent });
        Restart = Add(new ButtonAction(KeyCode.R));
        Left = Add(new ButtonAction(KeyCode.Left, KeyCode.A) { Behavior = ButtonBehavior.Independent });
        Right = Add(new ButtonAction(KeyCode.Right, KeyCode.D) { Behavior = ButtonBehavior.Independent });
        Up = Add(new ButtonAction(KeyCode.Up, KeyCode.W) { Behavior = ButtonBehavior.Independent });
        Down = Add(new ButtonAction(KeyCode.Down, KeyCode.S) { Behavior = ButtonBehavior.Independent });
    }

    public void CancelPointer()
    {
        _pointers.Reset();
        ButtonHeld = ButtonHovered = false;
    }

    public void Update(InputContext input, Box button, Box? board)
    {
        base.Update(input);
        Activated = board is null ? Confirm.Pressed : Restart.Pressed;
        Direction = this switch
        {
            { Left.Pressed: true } => MoveDirection.Left,
            { Right.Pressed: true } => MoveDirection.Right,
            { Up.Pressed: true } => MoveDirection.Up,
            { Down.Pressed: true } => MoveDirection.Down,
            _ => null
        };

        ButtonHovered = button.Contains(input.MousePosition);
        foreach (var change in _pointers.Process(input))
        {
            if (change.TryGetPress(out var press))
            {
                if (press.Button is not (null or MouseButton.Left)) continue;
                if (button.Contains(press.Position) || (press.Pointer.IsTouch && board?.Contains(press.Position) == true))
                    press.TryCapture(press.Pointer.Type);
            }
            else if (change.TryGetTracked(out var pointer) && pointer.Released)
            {
                if (button.Contains(pointer.StartPosition)) Activated |= button.Contains(pointer.Position);
                else Direction ??= Swipe(pointer.Displacement);
            }
        }

        ButtonHeld = false;
        foreach (var (_, held) in _pointers.Active)
            ButtonHeld |= button.Contains(held.StartPosition) && button.Contains(held.Position);
    }

    private static MoveDirection? Swipe(Vector2 delta)
    {
        if (MathF.Max(MathF.Abs(delta.X), MathF.Abs(delta.Y)) < SwipeDistance) return null;
        if (MathF.Abs(delta.X) > MathF.Abs(delta.Y))
            return delta.X > 0 ? MoveDirection.Right : MoveDirection.Left;
        return delta.Y > 0 ? MoveDirection.Down : MoveDirection.Up;
    }
}
