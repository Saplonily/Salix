namespace Salix.EC;

public partial class Scene
{
    private readonly struct Change
    {
        internal readonly object Target;
        internal readonly Entity? Owner;
        internal readonly bool Adding;

        internal Change(object target, Entity? owner, bool adding)
        {
            Target = target;
            Owner = owner;
            Adding = adding;
        }
    }

    private readonly List<Change> _changes = [];
    private int _batchEnd;

    public T Add<T>(T member) where T : SceneMember
    {
        ArgumentNullException.ThrowIfNull(member);
        RequireMutable();
        if (member.Scene is not null || member.PendingScene is not null)
        {
            throw new InvalidOperationException(SR.AlreadyOwned);
        }

        member.PendingScene = this;
        Enqueue(new Change(member, null, true));
        return member;
    }

    public void Remove(SceneMember member)
    {
        ArgumentNullException.ThrowIfNull(member);
        RequireMutable();
        if (member.Scene != this && member.PendingScene != this)
        {
            throw new InvalidOperationException(SR.NotOwned);
        }

        if (member.PendingScene == this && CancelAddition(member))
        {
            member.PendingScene = null;
            return;
        }

        Enqueue(new Change(member, null, false));
    }

    internal void AddComponent(Entity owner, Component component)
    {
        RequireMutable();
        component.PendingEntity = owner;
        Enqueue(new Change(component, owner, true));
    }

    internal void RemoveComponent(Entity owner, Component component)
    {
        RequireMutable();
        if (component.PendingEntity == owner && CancelAddition(component))
        {
            component.PendingEntity = null;
            return;
        }

        Enqueue(new Change(component, owner, false));
    }

    private bool CancelAddition(object target)
    {
        for (int i = _changes.Count - 1; i >= _batchEnd; i--)
        {
            if (_changes[i].Adding && ReferenceEquals(_changes[i].Target, target))
            {
                _changes.RemoveAt(i);
                return true;
            }
        }

        return false;
    }

    private void Enqueue(Change change)
    {
        _changes.Add(change);
        if (_phase == Phase.Idle)
        {
            CommitChanges();
        }
    }

    private void CommitChanges()
    {
        Phase previous = _phase;
        _phase = Phase.Committing;
        try
        {
            // Callbacks append to the tail. Never enumerate a list that can grow during a callback.
            while (_batchEnd < _changes.Count)
            {
                int start = _batchEnd;
                _batchEnd = _changes.Count;
                for (int i = start; i < _batchEnd; i++)
                {
                    Change change = _changes[i];
                    if (change.Owner is not null)
                    {
                        ApplyComponent(change.Owner, (Component)change.Target, change.Adding);
                    }
                    else if (change.Adding)
                    {
                        Enter((SceneMember)change.Target);
                    }
                    else
                    {
                        Leave((SceneMember)change.Target);
                    }
                }

                for (int i = start; i < _batchEnd; i++)
                {
                    Change change = _changes[i];
                    if (change.Adding)
                    {
                        Wake(change.Target);
                    }
                }
            }
        }
        finally
        {
            _changes.Clear();
            _batchEnd = 0;
            _phase = previous;
        }
    }

    private void Enter(SceneMember member)
    {
        member.PendingScene = null;
        member.Scene = this;
        Tracker.Add(member);
        member.Added(this);
        if (member is Entity entity && entity.AttachedComponents is not null)
        {
            foreach (Component component in entity.AttachedComponents)
            {
                Tracker.Add(component);
                component.Added(this);
            }
        }
    }

    private void Wake(object target)
    {
        if (target is Component component)
        {
            if (component.Scene == this)
            {
                component.Awake(this);
            }
        }
        else if (target is SceneMember member && member.Scene == this)
        {
            member.Awake(this);
            if (member is Entity entity && entity.AttachedComponents is not null)
            {
                foreach (Component child in entity.AttachedComponents)
                {
                    child.Awake(this);
                }
            }
        }
    }

    private void Leave(SceneMember member)
    {
        if (member.Scene != this)
        {
            return;
        }

        if (member is Entity entity && entity.AttachedComponents is not null)
        {
            foreach (Component component in entity.AttachedComponents)
            {
                LeaveComponent(component);
            }
        }

        member.Removed(this);
        try
        {
            (member as ISceneCleanup)?.Cleanup();
        }
        finally
        {
            Tracker.Remove(member);
            member.Scene = null;
        }
    }

    private void ApplyComponent(Entity owner, Component component, bool adding)
    {
        if (adding)
        {
            owner.Attach(component);
            if (owner.Scene == this)
            {
                Tracker.Add(component);
                component.Added(this);
            }
        }
        else if (component.Entity == owner)
        {
            if (owner.Scene == this)
            {
                LeaveComponent(component);
            }

            owner.Detach(component);
        }
    }

    private void LeaveComponent(Component component)
    {
        component.Removed(this);
        try
        {
            (component as ISceneCleanup)?.Cleanup();
        }
        finally
        {
            Tracker.Remove(component);
        }
    }
}
