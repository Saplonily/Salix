namespace Salix.EC;

public partial class Scene
{
    /// <summary>Broadcasts one event to active handlers in scene registration order.</summary>
    protected void DispatchInput(in InputEvent inputEvent)
        => DispatchInput(GetAll<IInputHandler>(), inputEvent);

    /// <summary>Broadcasts each event in the supplied window in delivery order, without consuming it.</summary>
    protected void DispatchInput(in InputContext input)
    {
        var handlers = GetAll<IInputHandler>();
        foreach (InputEvent inputEvent in input.Events)
        {
            DispatchInput(handlers, inputEvent);
        }
    }

    private static void DispatchInput(QueryView<IInputHandler> handlers, in InputEvent inputEvent)
    {
        foreach (IInputHandler handler in handlers)
        {
            if (handler is SceneMember { Active: true } or Component { Active: true, Entity.Active: true })
            {
                handler.HandleInput(inputEvent);
            }
        }
    }
}
