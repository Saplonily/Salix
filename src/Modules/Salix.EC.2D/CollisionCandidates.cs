using System.Numerics;
using Salix.Collision;

namespace Salix.EC;

internal readonly struct CollisionCandidates<T, TState> : Collision2D.ICastTargets where T : Collider2D
{
    internal readonly QueryView<T> Items;
    private readonly TState _state;
    private readonly Func<T, TState, bool>? _filter;

    internal CollisionCandidates(Scene scene, TState state, Func<T, TState, bool>? filter)
    {
        ArgumentNullException.ThrowIfNull(scene);
        Items = scene.GetComponents<T>();
        _state = state;
        _filter = filter;
    }

    internal bool Includes(T item) => item.Collidable && (_filter is null || _filter(item, _state));

    public bool Blocks(ReadOnlySpan<Shape2> moving, Vector2 start, Vector2 end)
    {
        foreach (T item in Items)
        {
            if (Includes(item) && Collision2D.IntroducesOverlap(moving, start, end, item.Shapes, item.Position))
            {
                return true;
            }
        }

        return false;
    }
}
