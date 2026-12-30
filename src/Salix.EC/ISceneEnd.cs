namespace Salix.EC;

/// <summary>Receives the final scene shutdown before resource cleanup.</summary>
public interface ISceneEnd
{
    void OnSceneEnd();
}

