using System.Numerics;
using Salix.Collision;

namespace Salix.EC;

/// <summary>One independently queryable region, defined in its Entity2D's local coordinates.</summary>
public class Collider2D : Component
{
    private OneOrMany<Shape2> _shapes;
    private bool _requiresWorldBounds;

    public bool Collidable { get; set; } = true;
    public ReadOnlySpan<Shape2> Shapes => OneOrMany<Shape2>.AsSpan(in _shapes);
    public Box2 LocalBounds { get; private set; }
    internal Vector2 Position => ((Entity2D)Entity!).Position;

    public Collider2D(Shape2 shape) => SetShape(shape);

    public Collider2D(params ReadOnlySpan<Shape2> shapes) => SetShapes(shapes);

    public void SetShape(Shape2 shape)
    {
        LocalBounds = shape.Bounds;
        _requiresWorldBounds = shape.RequiresWorldBounds;
        _shapes = new OneOrMany<Shape2>(shape);
    }

    public void SetShapes(params ReadOnlySpan<Shape2> shapes)
    {
        LocalBounds = Shape2.GetBounds(shapes, default, out bool requiresWorldBounds);
        _requiresWorldBounds = requiresWorldBounds;
        _shapes = new OneOrMany<Shape2>(shapes);
    }

    // Rounding translated centers or endpoints before expanding can change the outer edges.
    public Box2 GetBoundsAt(Vector2 position) => _requiresWorldBounds && position != default
        ? Shape2.GetBounds(Shapes, position)
        : LocalBounds.Translated(position);

    internal sealed override void ValidateOwner(Entity entity)
    {
        if (entity is not Entity2D)
        {
            throw new InvalidOperationException(SR2D.ColliderOwner);
        }
    }
}
