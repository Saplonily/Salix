using Salix.Resource;

namespace Salix.Tests.Resources;

[TestClass]
public sealed class TexturePixelsTests
{
    [TestMethod]
    [DataRow(DataFormat.R8G8B8A8Srgb)]
    [DataRow(DataFormat.R8G8B8A8Unorm)]
    public void PremultiplyAlpha_ConvertsStraightColorsInLinearSpace(DataFormat format)
    {
        byte[] pixels = [200, 30, 70, 0, 255, 128, 10, 128, 200, 30, 70, 255];

        TexturePixels.PremultiplyAlpha(pixels, format);

        byte[] expected = format == DataFormat.R8G8B8A8Srgb
            ? [0, 0, 0, 0, 188, 93, 5, 128, 200, 30, 70, 255]
            : [0, 0, 0, 0, 128, 64, 5, 128, 200, 30, 70, 255];
        CollectionAssert.AreEqual(expected, pixels);
    }

    [TestMethod]
    public void PremultiplyAlpha_RejectsUnsupportedOrIncompletePixelsBeforeWriting()
    {
        byte[] pixels = [255, 255, 255, 128, 42];

        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => TexturePixels.PremultiplyAlpha(pixels.AsSpan(0, 4), DataFormat.R8Unorm));
        Assert.ThrowsExactly<ArgumentException>(() => TexturePixels.PremultiplyAlpha(pixels, DataFormat.R8G8B8A8Unorm));

        CollectionAssert.AreEqual(new byte[] { 255, 255, 255, 128, 42 }, pixels);
    }
}
