using System.Numerics;
using Salix.Collision;

namespace Salix.EC;

public readonly struct CastHit2D<T> where T : Collider2D
{
    public T Collider { get; }
    public CastResult2D Result { get; }
    public int ShapeIndex => Result.ShapeIndex;
    public int MovingShapeIndex => Result.MovingShapeIndex;
    public float Fraction => Result.Fraction;
    public Vector2 Normal => Result.Normal;
    public Vector2 SafePosition => Result.SafePosition;

    internal CastHit2D(T collider, CastResult2D result)
    {
        Collider = collider;
        Result = result;
    }
}
