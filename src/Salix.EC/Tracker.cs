using System.Collections;

namespace Salix.EC;

internal sealed partial class Tracker
{
    private readonly QueryView<object> _members = new();
    private readonly Dictionary<Type, ISceneIndex> _indices = [];
    private readonly Dictionary<uint, QueryView<Entity>> _tags = [];
    private long _nextOrder;

    internal QueryView<T> Query<TSource, T>() where T : class => Index<TypeIndex<TSource, T>>().View;

    internal TIndex Index<TIndex>() where TIndex : class, ISceneIndex, new()
    {
        if (_indices.TryGetValue(typeof(TIndex), out ISceneIndex? existing))
        {
            return (TIndex)existing;
        }

        TIndex index = new();
        foreach (object member in _members)
        {
            index.Add(member);
        }

        _indices.Add(typeof(TIndex), index);
        return index;
    }

    internal TIndex? FindIndex<TIndex>() where TIndex : class, ISceneIndex
        => _indices.GetValueOrDefault(typeof(TIndex)) as TIndex;

    internal QueryView<Entity> Tagged(uint mask)
    {
        if (!_tags.TryGetValue(mask, out QueryView<Entity>? view))
        {
            view = new();
            foreach (Entity entity in Query<Entity, Entity>())
            {
                if ((entity.Tags & mask) != 0)
                {
                    view.Items.Add(entity);
                }
            }

            _tags.Add(mask, view);
        }

        return view;
    }

    internal void Add(object member)
    {
        _members.Items.Add(member);
        if (member is Entity entity)
        {
            entity.RegistrationOrder = _nextOrder++;
            ChangeTags(entity, 0, entity.Tags);
        }

        foreach (ISceneIndex index in _indices.Values)
        {
            index.Add(member);
        }
    }

    internal void Remove(object member)
    {
        _members.Remove(member);
        if (member is Entity entity)
        {
            ChangeTags(entity, entity.Tags, 0);
        }

        foreach (ISceneIndex index in _indices.Values)
        {
            index.Remove(member);
        }
    }

    internal void ChangeTags(Entity entity, uint previous, uint next)
    {
        foreach ((uint mask, QueryView<Entity> view) in _tags)
        {
            bool wasIncluded = (previous & mask) != 0;
            bool included = (next & mask) != 0;
            if (wasIncluded == included)
            {
                continue;
            }

            if (!included)
            {
                view.Remove(entity);
                continue;
            }

            int i = view.Count;
            while (i > 0 && view[i - 1].RegistrationOrder > entity.RegistrationOrder)
            {
                i--;
            }

            view.Items.Insert(i, entity);
        }
    }
}
