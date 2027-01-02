using System.Numerics;
using Salix.Collision;

namespace Salix.EC;

internal readonly struct OneOrMany<T>
{
    private readonly T _single;
    private readonly T[]? _many;

    internal OneOrMany(T item)
    {
        _single = item;
        _many = null;
    }

    internal OneOrMany(ReadOnlySpan<T> items)
    {
        _single = items.Length == 1 ? items[0] : default!;
        _many = items.Length == 1 ? null : items.ToArray();
    }

    internal static ReadOnlySpan<T> AsSpan(in OneOrMany<T> items)
        => items._many is null ? new ReadOnlySpan<T>(in items._single) : items._many;
}

