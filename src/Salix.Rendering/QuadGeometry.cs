using System.Numerics;

namespace Salix.Rendering;

internal static class QuadGeometry
{
    internal const int VertexCount = 4;
    internal const int IndexCount = 6;

    internal static ushort[] CreateIndices(int capacity)
    {
        ushort[] indices = new ushort[capacity * IndexCount];
        for (int quad = 0; quad < capacity; quad++)
        {
            int first = quad * VertexCount;
            int index = quad * IndexCount;
            indices[index] = (ushort)first;
            indices[index + 1] = (ushort)(first + 1);
            indices[index + 2] = (ushort)(first + 2);
            indices[index + 3] = (ushort)first;
            indices[index + 4] = (ushort)(first + 2);
            indices[index + 5] = (ushort)(first + 3);
        }
        return indices;
    }

    internal static void WriteSprite(Span<VertexPositionTextureColor> vertices, Vector2 position, Vector2 size,
        Vector4 tint, Vector2 uvStart, Vector2 uvEnd, float rotation, Vector2 pivot,
        Matrix3x2 transform, Vector2 targetSize)
    {
        Vector2 a = position;
        Vector2 b = position + new Vector2(size.X, 0);
        Vector2 c = position + size;
        Vector2 d = position + new Vector2(0, size.Y);
        if (rotation != 0)
        {
            var (sin, cos) = MathF.SinCos(rotation);
            a = Rotate(a);
            b = Rotate(b);
            c = Rotate(c);
            d = Rotate(d);

            Vector2 Rotate(Vector2 corner)
            {
                Vector2 delta = corner - pivot;
                return pivot + new Vector2(delta.X * cos - delta.Y * sin, delta.X * sin + delta.Y * cos);
            }
        }

        Write(vertices, a, b, c, d, tint, uvStart, uvEnd, transform, targetSize);
    }

    internal static void Write(Span<VertexPositionTextureColor> vertices, Vector2 a, Vector2 b, Vector2 c, Vector2 d,
        Vector4 tint, Vector2 uvStart, Vector2 uvEnd, Matrix3x2 transform, Vector2 targetSize)
    {
        vertices[0] = MakeVertex(a, uvStart);
        vertices[1] = MakeVertex(b, new Vector2(uvEnd.X, uvStart.Y));
        vertices[2] = MakeVertex(c, uvEnd);
        vertices[3] = MakeVertex(d, new Vector2(uvStart.X, uvEnd.Y));

        VertexPositionTextureColor MakeVertex(Vector2 corner, Vector2 uv)
        {
            Vector2 pixel = Vector2.Transform(corner, transform);
            Vector2 clip = pixel / targetSize * 2 - Vector2.One;
            clip.Y = -clip.Y;
            return new VertexPositionTextureColor(clip, uv, tint);
        }
    }
}
