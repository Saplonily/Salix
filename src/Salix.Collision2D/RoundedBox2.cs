using System.Numerics;

namespace Salix.Collision;

/// <summary>An axis-aligned outer box with a uniform corner radius capped at half its shorter side.</summary>
public readonly struct RoundedBox2
{
    public Box2 Bounds { get; }
    public float Radius { get; }
    public bool IsEmpty => Bounds.IsEmpty;

    public RoundedBox2(Vector2 position, Vector2 size, float radius) : this(new Box2(position, size), radius) { }

    public RoundedBox2(Box2 bounds, float radius)
    {
        Collision2D.RequireRadius(radius);
        Bounds = bounds;
        Radius = MathF.Min(radius, 0.5f * MathF.Min(bounds.Width, bounds.Height));
    }

    public RoundedBox2 Translated(Vector2 offset) => new(Bounds.Translated(offset), Radius);

    public bool Contains(Vector2 point)
    {
        if (Radius == 0)
        {
            return Bounds.Contains(point);
        }

        Collision2D.RequireFinite(point);
        return ContactRegion.Between(point, this).ContainsOrigin();
    }
}
