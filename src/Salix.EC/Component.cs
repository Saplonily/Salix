namespace Salix.EC;

/// <summary>An entity-owned behavior. Attachment and scene membership have separate lifetimes.</summary>
public abstract class Component
{
    public Entity? Entity { get; internal set; }
    public Scene? Scene => Entity?.Scene;
    public bool Active { get; set; } = true;
    internal Entity? PendingEntity { get; set; }
    internal virtual void ValidateOwner(Entity entity) { }

    protected internal virtual void Attached(Entity entity) { }
    protected internal virtual void Detached(Entity entity) { }
    protected internal virtual void Added(Scene scene) { }
    protected internal virtual void Awake(Scene scene) { }
    protected internal virtual void Removed(Scene scene) { }
}
