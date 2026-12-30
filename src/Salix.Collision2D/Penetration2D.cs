using System.Numerics;

namespace Salix.Collision;

/// <summary>A shortest displacement that separates the first primitive from the second.</summary>
public readonly struct Penetration2D
{
    public Vector2 Normal { get; }
    public float Depth { get; }
    public Vector2 Translation => Normal * Depth;

    internal Penetration2D(Vector2 normal, double depth)
    {
        Normal = normal;
        Depth = (float)depth;
    }
}
