using System.Numerics;
using Salix.Collision;

namespace Salix.EC;

/// <summary>A lazy query borrowing its input shapes. Each enumeration reads the current scene.</summary>
public readonly ref struct OverlapQuery<T> where T : Collider2D
{
    private readonly OverlapQuery<T, Predicate<T>?> _query;

    internal OverlapQuery(OverlapQuery<T, Predicate<T>?> query) => _query = query;

    public OverlapQuery<T, Predicate<T>?>.Enumerator GetEnumerator() => _query.GetEnumerator();
    public bool Any() => _query.Any();
    public T? FirstOrDefault() => _query.FirstOrDefault();
    public void Collect(List<T> results) => _query.Collect(results);
}
