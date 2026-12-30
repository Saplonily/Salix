using Salix.Actions;

namespace Salix.Sample.Skytrail;

internal sealed class TrailControls : InputActions
{
    public AxisAction Move { get; }
    public ButtonAction Jump { get; }
    public ButtonAction Pause { get; }
    public ButtonAction Return { get; }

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
}
