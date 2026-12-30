using Salix.Actions;

namespace Salix.Sample.CraftGame;

internal sealed class CraftFrameControls : InputActions
{
    public ButtonAction Exit { get; }
    public ButtonAction Confirm { get; }
    public ButtonAction PrimaryClick { get; }
    public ButtonAction SecondaryClick { get; }
    public ButtonAction Jump { get; }
    public ButtonAction BreakBlock { get; }
    public ButtonAction PlaceBlock { get; }
    public ButtonAction[] Hotbar { get; }

    public CraftFrameControls()
    {
        Exit = Add(new ButtonAction(KeyCode.Escape));
        Confirm = Add(new ButtonAction(KeyCode.Enter));
        PrimaryClick = Add(new ButtonAction(MouseButton.Left));
        SecondaryClick = Add(new ButtonAction(MouseButton.Right));
        Jump = Add(new ButtonAction(KeyCode.Space));
        BreakBlock = Add(new ButtonAction(KeyCode.Q));
        PlaceBlock = Add(new ButtonAction(KeyCode.E));
        Hotbar =
        [
            Add(new ButtonAction(KeyCode.Digit1)),
            Add(new ButtonAction(KeyCode.Digit2)),
            Add(new ButtonAction(KeyCode.Digit3))
        ];
    }
}

internal sealed class CraftFixedControls : InputActions
{
    public ButtonAction Exit { get; }
    public StickAction Move { get; }
    public StickAction Look { get; }

    public CraftFixedControls()
    {
        Exit = Add(new ButtonAction(KeyCode.Escape));
        Move = Add(new StickAction(new DirectionalStick(
            new DirectionalAxis(KeyCode.A, KeyCode.D),
            new DirectionalAxis(KeyCode.S, KeyCode.W))));
        Look = Add(new StickAction(new DirectionalStick(
            new DirectionalAxis(KeyCode.Left, KeyCode.Right),
            new DirectionalAxis(KeyCode.Down, KeyCode.Up))));
    }
}
