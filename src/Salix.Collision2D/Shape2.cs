using System.Numerics;
using System.Runtime.InteropServices;

namespace Salix.Collision;

/// <summary>An area primitive stored by value. The default value is an empty box.</summary>
public readonly struct Shape2
{
    [StructLayout(LayoutKind.Explicit)]
    private struct ShapeData
    {
        [FieldOffset(0)] internal Box2 Box;
        [FieldOffset(0)] internal Circle2 Circle;
        [FieldOffset(0)] internal Capsule2 Capsule;
        [FieldOffset(0)] internal OrientedBox2 OrientedBox;
        [FieldOffset(0)] internal RoundedBox2 RoundedBox;
    }

    private readonly ShapeData _data;
    public ShapeKind Kind { get; }
    internal bool RequiresWorldBounds => Kind is ShapeKind.Circle or ShapeKind.Capsule or ShapeKind.OrientedBox;

    public bool IsEmpty => Kind switch
    {
        ShapeKind.Box => _data.Box.IsEmpty,
        ShapeKind.Circle => _data.Circle.IsEmpty,
        ShapeKind.Capsule => _data.Capsule.IsEmpty,
        ShapeKind.OrientedBox => _data.OrientedBox.IsEmpty,
        ShapeKind.RoundedBox => _data.RoundedBox.IsEmpty,
        _ => throw new System.Diagnostics.UnreachableException()
    };

    public Box2 Bounds => Kind switch
    {
        ShapeKind.Box => _data.Box,
        ShapeKind.Circle => _data.Circle.Bounds,
        ShapeKind.Capsule => _data.Capsule.Bounds,
        ShapeKind.OrientedBox => _data.OrientedBox.Bounds,
        ShapeKind.RoundedBox => _data.RoundedBox.Bounds,
        _ => throw new System.Diagnostics.UnreachableException()
    };

    public Shape2(Box2 box)
    {
        _data = new ShapeData { Box = box };
        Kind = ShapeKind.Box;
    }

    public Shape2(Circle2 circle)
    {
        _data = new ShapeData { Circle = circle };
        Kind = ShapeKind.Circle;
    }

    public Shape2(Capsule2 capsule)
    {
        _data = new ShapeData { Capsule = capsule };
        Kind = ShapeKind.Capsule;
    }

    public Shape2(OrientedBox2 box)
    {
        _data = new ShapeData { OrientedBox = box };
        Kind = ShapeKind.OrientedBox;
    }

    public Shape2(RoundedBox2 box)
    {
        _data = new ShapeData { RoundedBox = box };
        Kind = ShapeKind.RoundedBox;
    }

    public static implicit operator Shape2(Box2 box) => new(box);
    public static implicit operator Shape2(Circle2 circle) => new(circle);
    public static implicit operator Shape2(Capsule2 capsule) => new(capsule);
    public static implicit operator Shape2(OrientedBox2 box) => new(box);
    public static implicit operator Shape2(RoundedBox2 box) => new(box);

    public Box2 AsBox() => Kind == ShapeKind.Box ? _data.Box : throw new InvalidOperationException(SR.WrongShape);
    public Circle2 AsCircle() => Kind == ShapeKind.Circle ? _data.Circle : throw new InvalidOperationException(SR.WrongShape);
    public Capsule2 AsCapsule() => Kind == ShapeKind.Capsule ? _data.Capsule : throw new InvalidOperationException(SR.WrongShape);
    public OrientedBox2 AsOrientedBox() => Kind == ShapeKind.OrientedBox ? _data.OrientedBox : throw new InvalidOperationException(SR.WrongShape);
    public RoundedBox2 AsRoundedBox() => Kind == ShapeKind.RoundedBox ? _data.RoundedBox : throw new InvalidOperationException(SR.WrongShape);

    public Shape2 Translated(Vector2 offset) => Kind switch
    {
        ShapeKind.Box => new Shape2(_data.Box.Translated(offset)),
        ShapeKind.Circle => new Shape2(_data.Circle.Translated(offset)),
        ShapeKind.Capsule => new Shape2(_data.Capsule.Translated(offset)),
        ShapeKind.OrientedBox => new Shape2(_data.OrientedBox.Translated(offset)),
        ShapeKind.RoundedBox => new Shape2(_data.RoundedBox.Translated(offset)),
        _ => throw new System.Diagnostics.UnreachableException()
    };

    public static Box2 GetBounds(ReadOnlySpan<Shape2> shapes, Vector2 position = default)
    {
        Collision2D.RequireFinite(position);
        return GetBounds(shapes, position, out _);
    }

    internal static Box2 GetBounds(ReadOnlySpan<Shape2> shapes, Vector2 position, out bool requiresWorldBounds)
    {
        requiresWorldBounds = false;
        if (shapes.IsEmpty)
        {
            return new Box2(position, default);
        }

        Vector2 min = new(float.PositiveInfinity), max = new(float.NegativeInfinity);
        foreach (Shape2 shape in shapes)
        {
            requiresWorldBounds |= shape.RequiresWorldBounds;
            Box2 next = position == default ? shape.Bounds : shape.Translated(position).Bounds;
            min = Vector2.Min(min, next.Min);
            max = Vector2.Max(max, next.Max);
        }

        return Box2.FromMinMax(min, max);
    }
}
