using System.Numerics;
using System.Runtime.InteropServices;

namespace Salix;

/// <summary>A packed 2D vertex with a position, texture coordinates, and a linear RGBA color.</summary>
/// <param name="Position">The XY position in the coordinate space expected by the vertex shader.</param>
/// <param name="TextureCoordinate">Texture coordinates, typically normalized UVs.</param>
/// <param name="Color">Linear RGBA color.</param>
[StructLayout(LayoutKind.Sequential)]
public readonly record struct VertexPositionTextureColor(Vector2 Position, Vector2 TextureCoordinate, Vector4 Color)
{
    /// <summary>Number of bytes between consecutive vertices.</summary>
    public const int Stride = 8 * sizeof(float);

    public static VertexFormat Format { get; } = new(
        new VertexAttribute(0, "POSITION", 0, DataFormat.R32G32Float, 0, Stride),
        new VertexAttribute(1, "TEXCOORD", 0, DataFormat.R32G32Float, 2 * sizeof(float), Stride),
        new VertexAttribute(2, "COLOR", 0, DataFormat.R32G32B32A32Float, 4 * sizeof(float), Stride));
}
