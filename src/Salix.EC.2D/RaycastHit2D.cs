using System.Numerics;
using Salix.Collision;

namespace Salix.EC;

public readonly struct RaycastHit2D<T> where T : Collider2D
{
    public T Collider { get; }
    public RaycastResult2D Result { get; }
    public int ShapeIndex => Result.ShapeIndex;
    public float Fraction => Result.Fraction;
    public Vector2 Normal => Result.Normal;
    public Vector2 Position => Result.Position;

    internal RaycastHit2D(T collider, RaycastResult2D result)
    {
        Collider = collider;
        Result = result;
    }
}

