using System.Collections;

namespace Salix.EC;

/// <summary>A live, read-only view in registration order. Reuse the view, not its enumerator, across changes.</summary>
public sealed class QueryView<T> : IReadOnlyList<T> where T : class
{
    internal readonly List<T> Items = [];
    internal QueryView() { }

    public int Count => Items.Count;
    public T this[int index] => Items[index];
    public List<T>.Enumerator GetEnumerator() => Items.GetEnumerator();
    IEnumerator<T> IEnumerable<T>.GetEnumerator() => GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    internal T? First => Count == 0 ? null : Items[0];

    internal void Remove(T value)
    {
        for (int i = 0; i < Items.Count; i++)
        {
            if (ReferenceEquals(Items[i], value))
            {
                Items.RemoveAt(i);
                return;
            }
        }
    }
}

