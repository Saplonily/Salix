using System.Numerics;
using System.Runtime.InteropServices;

namespace Salix.Tests;

[TestClass]
public sealed class VertexPositionTextureColorTests
{
    [TestMethod]
    public void Attributes_MatchPackedVertexDataAndShaderInputs()
    {
        VertexPositionTextureColor[] vertices =
        [
            new(new Vector2(1, 2), new Vector2(3, 4), new Vector4(5, 6, 7, 8)),
            new(new Vector2(9, 10), new Vector2(11, 12), new Vector4(13, 14, 15, 16))
        ];
        ReadOnlySpan<byte> bytes = MemoryMarshal.AsBytes(vertices.AsSpan());

        Assert.AreEqual(32, VertexPositionTextureColor.Stride);
        Assert.AreEqual(64, bytes.Length);
        CollectionAssert.AreEqual(new float[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16 },
            MemoryMarshal.Cast<byte, float>(bytes).ToArray());
        CollectionAssert.AreEqual(new[]
        {
            new VertexAttribute(0, "POSITION", 0, DataFormat.R32G32Float, 0, 32),
            new VertexAttribute(1, "TEXCOORD", 0, DataFormat.R32G32Float, 8, 32),
            new VertexAttribute(2, "COLOR", 0, DataFormat.R32G32B32A32Float, 16, 32)
        }, VertexPositionTextureColor.Format.Attributes.ToArray());
    }
}
