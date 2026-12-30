namespace Salix.Tests.Resources;

using Salix.Resource;
using StbImageWriteSharp;
using ImageWriteComponents = StbImageWriteSharp.ColorComponents;

/// <summary>Tests for <see cref="PngImageDecoder"/>: decodes a known PNG back to the exact pixels that produced it.</summary>
[TestClass]
public sealed class PngImageDecoderTests
{
    // A 2x2 image: red, green on the top row, blue, white on the bottom row, all opaque.
    private static readonly byte[] QuadrantPixels =
    [
        220, 40, 40, 255, 40, 200, 60, 255,
        50, 80, 220, 255, 230, 200, 60, 255
    ];

    [TestMethod]
    public void Decode_RestoresTheEncodedPixels()
    {
        byte[] png = EncodePng(2, 2, QuadrantPixels);
        PngImageDecoder decoder = new();

        RawImageData image = decoder.Decode(png);

        Assert.AreEqual(2, image.Width);
        Assert.AreEqual(2, image.Height);
        Assert.AreEqual(DataFormat.R8G8B8A8Srgb, image.Format);
        CollectionAssert.AreEqual(QuadrantPixels, image.Pixels);
    }

    [TestMethod]
    public void Decode_ReportsTheRequestedFormatWithoutChangingPixels()
    {
        byte[] pixels = [10, 20, 30, 255];
        byte[] png = EncodePng(1, 1, pixels);
        PngImageDecoder decoder = new(DataFormat.R8G8B8A8Unorm);

        RawImageData image = decoder.Decode(png);

        Assert.AreEqual(DataFormat.R8G8B8A8Unorm, image.Format);
        CollectionAssert.AreEqual(pixels, image.Pixels);
    }

    [TestMethod]
    public void Decode_EmptyData_Throws()
    {
        PngImageDecoder decoder = new();

        Assert.ThrowsExactly<InvalidDataException>(() => decoder.Decode(ReadOnlySpan<byte>.Empty));
    }

    [TestMethod]
    public void Decode_Garbage_Throws()
    {
        PngImageDecoder decoder = new();

        Assert.ThrowsExactly<InvalidDataException>(() => decoder.Decode([0xDE, 0xAD, 0xBE, 0xEF]));
    }

    [TestMethod]
    public void UnsupportedFormat_ThrowsWhenConstructed()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new PngImageDecoder(DataFormat.R32G32B32A32Float));
    }

    private static byte[] EncodePng(int width, int height, byte[] rgba)
    {
        using MemoryStream stream = new();
        new ImageWriter().WritePng(rgba, width, height, ImageWriteComponents.RedGreenBlueAlpha, stream);
        return stream.ToArray();
    }
}
