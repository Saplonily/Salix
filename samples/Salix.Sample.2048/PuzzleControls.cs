using Salix.Actions;

namespace Salix.Sample2048;

internal sealed class PuzzleControls : InputActions
{
    public ButtonAction Exit { get; }
    public ButtonAction Confirm { get; }
    public ButtonAction Click { get; }
    public ButtonAction Restart { get; }
    public ButtonAction Left { get; }
    public ButtonAction Right { get; }
    public ButtonAction Up { get; }
    public ButtonAction Down { get; }

    public PuzzleControls()
    {
        Exit = Add(new ButtonAction(KeyCode.Escape));
        Confirm = Add(new ButtonAction(KeyCode.Enter, KeyCode.Space) { Behavior = ButtonBehavior.Independent });
        Click = Add(new ButtonAction(MouseButton.Left));
        Restart = Add(new ButtonAction(KeyCode.R));
        Left = Add(new ButtonAction(KeyCode.Left, KeyCode.A) { Behavior = ButtonBehavior.Independent });
        Right = Add(new ButtonAction(KeyCode.Right, KeyCode.D) { Behavior = ButtonBehavior.Independent });
        Up = Add(new ButtonAction(KeyCode.Up, KeyCode.W) { Behavior = ButtonBehavior.Independent });
        Down = Add(new ButtonAction(KeyCode.Down, KeyCode.S) { Behavior = ButtonBehavior.Independent });
    }
}
