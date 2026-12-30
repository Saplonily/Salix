using System.Numerics;

namespace Salix.Collision;

/// <summary>An axis-aligned box. A zero extent on either axis makes the box empty.</summary>
public readonly struct Box2
{
    public Vector2 Min { get; }
    public Vector2 Max { get; }
    public Vector2 Position => Min;
    public Vector2 Size => Max - Min;
    public Vector2 Center => Min + Size * 0.5f;
    public float Left => Min.X;
    public float Top => Min.Y;
    public float Right => Max.X;
    public float Bottom => Max.Y;
    public float Width => Right - Left;
    public float Height => Bottom - Top;
    public bool IsEmpty => Left == Right || Top == Bottom;

    public Box2(float x, float y, float width, float height)
        : this(new Vector2(x, y), new Vector2(width, height)) { }

    public Box2(Vector2 position, Vector2 size)
    {
        Collision2D.RequireFinite(position);
        RequireSize(size, nameof(size));
        Min = position;
        Max = position + size;
        Collision2D.RequireFinite(Max, nameof(size));
    }

    private Box2((Vector2 Min, Vector2 Max) bounds)
    {
        Min = bounds.Min;
        Max = bounds.Max;
    }

    public static Box2 FromMinMax(Vector2 min, Vector2 max)
    {
        Collision2D.RequireFinite(min);
        RequireSize(max - min, nameof(max));
        return new Box2((min, max));
    }

    public static Box2 FromCenter(Vector2 center, Vector2 size)
    {
        RequireSize(size, nameof(size));
        Vector2 half = size * 0.5f;
        return FromMinMax(center - half, center + half);
    }

    public bool Contains(Vector2 point)
    {
        Collision2D.RequireFinite(point);
        return point.X >= Left && point.X < Right && point.Y >= Top && point.Y < Bottom;
    }

    public Box2 Translated(Vector2 offset) => FromMinMax(Min + offset, Max + offset);

    public Box2 Inflated(float amount)
    {
        if (!float.IsFinite(amount))
        {
            throw new ArgumentOutOfRangeException(nameof(amount), SR.NonFinite);
        }

        Vector2 delta = new(amount);
        return FromMinMax(Vector2.Min(Min - delta, Center), Vector2.Max(Max + delta, Center));
    }

    internal static void RequireSize(Vector2 size, string name)
    {
        Collision2D.RequireFinite(size, name);
        if (size.X < 0 || size.Y < 0)
        {
            throw new ArgumentOutOfRangeException(name, SR.NegativeSize);
        }
    }
}
