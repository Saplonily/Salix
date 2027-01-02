using System.Numerics;

namespace Salix.Collision;

public readonly struct RaycastResult2D
{
    public float Fraction => (float)Time;
    public Vector2 Normal { get; }
    public Vector2 Position { get; }
    public int ShapeIndex { get; }
    internal double Time { get; }

    internal RaycastResult2D(double time, Vector2 normal, Vector2 position, int shapeIndex)
    {
        Time = time;
        Normal = normal;
        Position = position;
        ShapeIndex = shapeIndex;
    }
}

