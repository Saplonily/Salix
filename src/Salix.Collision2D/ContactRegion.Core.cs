using System.Numerics;
using System.Runtime.CompilerServices;

namespace Salix.Collision;

internal readonly partial struct ContactRegion
{
    [InlineArray(8)]
    private struct Vertices
    {
        private Vector2D _first;
    }

    private ContactRegion(Core moving, Core target)
    {
        Vector2D center = target.Center - moving.Center;
        _radius = moving.Radius + target.Radius;
        Span<Vector2D> axes = stackalloc Vector2D[4];
        int count = 0;
        Insert(axes, ref count, moving.U);
        Insert(axes, ref count, moving.V);
        Insert(axes, ref count, target.U);
        Insert(axes, ref count, target.V);

        Vector2D half = default;
        bool aligned = true;
        foreach (Vector2D axis in axes[..count])
        {
            half += axis;
            aligned &= axis.X == 0 || axis.Y == 0;
        }

        if (aligned)
        {
            _vertices[0] = center - half;
            _vertices[1] = center + half;
            return;
        }

        // Walk half the boundary in angular order. Opposite vertices are symmetric,
        // so four distinct segment directions produce at most eight vertices.
        _edgeCount = count * 2;
        for (int i = 0; i < count; i++)
        {
            _vertices[i] = center - half;
            _vertices[i + count] = center + half;
            half -= axes[i] * 2;
        }
    }

    private static void Insert(Span<Vector2D> axes, ref int count, Vector2D axis)
    {
        if (axis.X == 0 && axis.Y == 0)
        {
            return;
        }

        if (axis.Y < 0 || axis.Y == 0 && axis.X < 0)
        {
            axis = -axis;
        }

        int index = 0;
        while (index < count && axes[index].Cross(axis) > 0)
        {
            index++;
        }

        if (index < count && axes[index].Cross(axis) == 0)
        {
            axes[index] += axis;
            return;
        }

        axes[index..count].CopyTo(axes[(index + 1)..]);
        axes[index] = axis;
        count++;
    }
}
