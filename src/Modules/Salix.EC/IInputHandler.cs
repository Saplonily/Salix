namespace Salix.EC;

/// <summary>Receives input events explicitly broadcast by the scene during an update.</summary>
public interface IInputHandler
{
    void HandleInput(in InputEvent inputEvent);
}

