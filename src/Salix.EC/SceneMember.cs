namespace Salix.EC;

/// <summary>An entity or a component owned directly by a scene.</summary>
public abstract class SceneMember
{
    private protected SceneMember() { }

    public Scene? Scene { get; internal set; }
    public bool Active { get; set; } = true;
    internal Scene? PendingScene { get; set; }

    protected internal virtual void Added(Scene scene) { }
    protected internal virtual void Awake(Scene scene) { }
    protected internal virtual void Removed(Scene scene) { }
}
