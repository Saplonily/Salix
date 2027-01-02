namespace Salix.EC;

/// <summary>Owns scene membership, queries and the default update order. A finished scene cannot be restarted.</summary>
public partial class Scene : IDisposable
{
    private enum Phase { Idle, Updating, Committing, Drawing, Ending, Ended }

    private Phase _phase;
    private ECGame? _game;
    internal Tracker Tracker { get; } = new();
    public ECGame Game => _game ?? throw new InvalidOperationException(SR.SceneNotRunning);

    public QueryView<T> GetEntities<T>() where T : class => Tracker.Query<Entity, T>();
    public QueryView<T> GetComponents<T>() where T : class => Tracker.Query<Component, T>();
    public QueryView<T> GetSceneComponents<T>() where T : class => Tracker.Query<SceneComponent, T>();
    public QueryView<T> GetAll<T>() where T : class => Tracker.Query<object, T>();
    public T? GetEntity<T>() where T : class => GetEntities<T>().First;
    public T? GetComponent<T>() where T : class => GetComponents<T>().First;
    public T? GetSceneComponent<T>() where T : class => GetSceneComponents<T>().First;
    public T? Get<T>() where T : class => GetAll<T>().First;

    /// <summary>Matches any bit in the mask, once per entity, in scene insertion order.</summary>
    public QueryView<Entity> GetEntities(uint mask) => Tracker.Tagged(mask);

    protected virtual void OnBegin() { }
    protected virtual void OnEnd() { }
    protected virtual void OnRender(in FrameTime time) { }
    protected virtual void OnResize(int width, int height) { }

    internal void RequireAvailable()
    {
        if (_phase != Phase.Idle || _game is not null)
        {
            throw new InvalidOperationException(SR.SceneUnavailable);
        }
    }

    internal void Begin(ECGame game)
    {
        _game = game;
        _phase = Phase.Updating;
        try
        {
            OnBegin();
            CommitChanges();
            foreach (ISceneBegin listener in GetAll<ISceneBegin>())
            {
                listener.OnSceneBegin();
            }

            CommitChanges();
        }
        finally
        {
            _phase = Phase.Idle;
        }
    }

    internal void Resize(int width, int height) => OnResize(width, height);

    public void Update(in UpdateContext context) => RunStep(context, fixedStep: false);
    public void FixedUpdate(in UpdateContext context) => RunStep(context, fixedStep: true);

    private void RunStep(in UpdateContext context, bool fixedStep)
    {
        RequireIdle();
        _phase = Phase.Updating;
        try
        {
            if (fixedStep)
            {
                OnFixedUpdate(context);
            }
            else
            {
                OnUpdate(context);
            }

            CommitChanges();
        }
        finally
        {
            _phase = Phase.Idle;
        }
    }

    protected virtual void OnUpdate(in UpdateContext context) => UpdateMembers(context);

    protected virtual void OnFixedUpdate(in UpdateContext context) { }

    /// <summary>Updates active scene components, then active entities, each in registration order.</summary>
    protected void UpdateMembers(in UpdateContext context)
    {
        foreach (SceneComponent component in GetSceneComponents<SceneComponent>())
        {
            if (component.Active && component is IUpdate behavior)
            {
                behavior.Update(context);
            }
        }

        foreach (Entity entity in GetEntities<Entity>())
        {
            if (entity.Active)
            {
                entity.Update(context);
            }
        }
    }

    /// <summary>Updates only active entities matching any mask bit, without running scene components.</summary>
    protected void UpdateOnly(in UpdateContext context, uint mask)
    {
        foreach (Entity entity in GetEntities<Entity>())
        {
            if (entity.Active && (entity.Tags & mask) != 0)
            {
                entity.Update(context);
            }
        }
    }

    internal void Render(in FrameTime time)
    {
        using var scope = EnterDrawing();
        OnRender(time);
    }

    internal DrawingScope EnterDrawing()
    {
        if (_phase == Phase.Drawing)
        {
            return default;
        }

        RequireIdle();
        _phase = Phase.Drawing;
        return new DrawingScope(this);
    }

    internal readonly ref struct DrawingScope
    {
        private readonly Scene? _owner;

        internal DrawingScope(Scene owner) => _owner = owner;

        public void Dispose()
        {
            if (_owner is not null)
            {
                _owner._phase = Phase.Idle;
            }
        }
    }

    internal void RequireMutable()
    {
        if (_phase is Phase.Drawing or Phase.Ending or Phase.Ended)
        {
            throw new InvalidOperationException(SR.MutationForbidden);
        }
    }

    private void RequireIdle()
    {
        if (_phase != Phase.Idle)
        {
            throw new InvalidOperationException(SR.SceneBusy);
        }
    }

    /// <summary>Ends membership lifetimes without detaching the object graph or synthesizing removals.</summary>
    public void Dispose()
    {
        if (_phase == Phase.Ended)
        {
            return;
        }

        RequireIdle();
        _phase = Phase.Ending;
        try
        {
            try
            {
                // A queued replacement may be disposed on exit before it ever becomes current.
                if (_game is not null)
                {
                    OnEnd();
                    foreach (ISceneEnd listener in GetAll<ISceneEnd>())
                    {
                        listener.OnSceneEnd();
                    }
                }
            }
            finally
            {
                CleanupMembers();
            }
        }
        finally
        {
            _game = null;
            _phase = Phase.Ended;
        }
    }

    private void CleanupMembers()
    {
        QueryView<ISceneCleanup> members = GetAll<ISceneCleanup>();
        List<Exception>? failures = null;
        // Entity resources may still need a scene component to unregister them.
        for (int pass = 0; pass < 2; pass++)
        {
            for (int i = members.Count - 1; i >= 0; i--)
            {
                ISceneCleanup member = members[i];
                if ((member is SceneComponent) != (pass == 1))
                {
                    continue;
                }

                try
                {
                    member.Cleanup();
                }
                catch (Exception error)
                {
                    (failures ??= []).Add(error);
                }
            }
        }

        if (failures is not null)
        {
            throw new AggregateException(failures);
        }
    }
}
