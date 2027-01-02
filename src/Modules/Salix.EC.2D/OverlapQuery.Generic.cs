using System.Numerics;
using Salix.Collision;

namespace Salix.EC;

/// <summary>An overlap query with explicit filter state.</summary>
public readonly ref partial struct OverlapQuery<T, TState> where T : Collider2D
{
    private readonly CollisionCandidates<T, TState> _candidates;
    private readonly Shape2 _single;
    private readonly ReadOnlySpan<Shape2> _shapes;
    private readonly Vector2 _position;

    internal OverlapQuery(CollisionCandidates<T, TState> candidates, Shape2 single, ReadOnlySpan<Shape2> shapes, Vector2 position)
    {
        Collision2D.RequireFinite(position);
        _candidates = candidates;
        _single = single;
        _shapes = shapes;
        _position = position;
    }

    public Enumerator GetEnumerator() => new(this);
    public bool Any() => GetEnumerator().MoveNext();

    public T? FirstOrDefault()
    {
        var iterator = GetEnumerator();
        return iterator.MoveNext() ? iterator.Current : null;
    }

    public void Collect(List<T> results)
    {
        ArgumentNullException.ThrowIfNull(results);
        results.Clear();
        foreach (T item in this)
        {
            results.Add(item);
        }
    }

}

