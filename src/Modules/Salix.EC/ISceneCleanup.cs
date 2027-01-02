namespace Salix.EC;

/// <summary>Releases scene-bound resources on removal or scene shutdown, once per membership.</summary>
public interface ISceneCleanup
{
    void Cleanup();
}

