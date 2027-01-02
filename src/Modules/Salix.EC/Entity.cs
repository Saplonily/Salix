namespace Salix.EC;

public class Entity : SceneMember, IUpdate
{
    private QueryView<Component>? _components;
    private uint _tags;

    internal long RegistrationOrder { get; set; }
    internal QueryView<Component>? AttachedComponents => _components;
    public QueryView<Component> Components => _components ??= new();

    public uint Tags
    {
        get => _tags;
        set
        {
            Scene?.RequireMutable();
            Scene?.Tracker.ChangeTags(this, _tags, value);
            _tags = value;
        }
    }

    public T Add<T>(T component) where T : Component
    {
        ArgumentNullException.ThrowIfNull(component);
        if (component.Entity is not null || component.PendingEntity is not null)
        {
            throw new InvalidOperationException(SR.AlreadyOwned);
        }

        component.ValidateOwner(this);
        if (Scene is null)
        {
            Attach(component);
        }
        else
        {
            Scene.AddComponent(this, component);
        }

        return component;
    }

    public void Remove(Component component)
    {
        ArgumentNullException.ThrowIfNull(component);
        if (component.Entity != this && component.PendingEntity != this)
        {
            throw new InvalidOperationException(SR.NotOwned);
        }

        if (Scene is null)
        {
            Detach(component);
        }
        else
        {
            Scene.RemoveComponent(this, component);
        }
    }

    public T? GetComponent<T>() where T : class
    {
        if (_components is not null)
        {
            foreach (Component component in _components)
            {
                if (component is T value)
                {
                    return value;
                }
            }
        }

        return null;
    }

    internal void Attach(Component component)
    {
        component.PendingEntity = null;
        component.Entity = this;
        Components.Items.Add(component);
        component.Attached(this);
    }

    internal void Detach(Component component)
    {
        Components.Remove(component);
        component.Entity = null;
        component.Detached(this);
    }

    public virtual void Update(in UpdateContext context)
    {
        if (_components is null)
        {
            return;
        }

        foreach (Component component in _components)
        {
            if (component.Active && component is IUpdate behavior)
            {
                behavior.Update(context);
            }
        }
    }
}
