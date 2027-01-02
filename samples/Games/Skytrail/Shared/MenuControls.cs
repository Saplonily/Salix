using Salix.Actions;

namespace Salix.Sample.Skytrail;

internal sealed class MenuControls : InputActions
{
    public ButtonAction Exit { get; }
    public ButtonAction Restart { get; }

    public MenuControls()
    {
        Exit = Add(new ButtonAction(KeyCode.Escape));
        Restart = Add(new ButtonAction(KeyCode.R));
    }
}

