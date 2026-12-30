using Salix.Actions;

namespace Salix.Sample.FlappyBird;

internal sealed class FlightControls : InputActions
{
    public ButtonAction Exit { get; }
    public ButtonAction Screenshot { get; }
    public ButtonAction Flap { get; }

    public FlightControls()
    {
        Exit = Add(new ButtonAction(KeyCode.Escape));
        Screenshot = Add(new ButtonAction(KeyCode.F12));
        Flap = Add(new ButtonAction(KeyCode.Space, MouseButton.Left) { Behavior = ButtonBehavior.Independent });
    }
}
