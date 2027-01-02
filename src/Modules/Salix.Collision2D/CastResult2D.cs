using System.Numerics;

namespace Salix.Collision;

public readonly struct CastResult2D
{
    public float Fraction => (float)Time;
    public Vector2 Normal { get; }
    /// <summary>The translated origin to use instead of reconstructing it from the rounded fraction.</summary>
    public Vector2 SafePosition { get; }
    public int MovingShapeIndex { get; }
    public int ShapeIndex { get; }
    internal double Time { get; }

    internal CastResult2D(double time, Vector2 normal, Vector2 safePosition, int movingShapeIndex, int shapeIndex)
    {
        Time = time;
        Normal = normal;
        SafePosition = safePosition;
        MovingShapeIndex = movingShapeIndex;
        ShapeIndex = shapeIndex;
    }
}

