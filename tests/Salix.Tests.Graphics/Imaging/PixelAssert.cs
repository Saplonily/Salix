namespace Salix.Tests.Graphics;

/// <summary>Pixel expectations shared by the scene layout probes.</summary>
internal static class PixelAssert
{
    /// <summary>Per-channel tolerance for layout probes; covers the sRGB round trip and driver rounding.</summary>
    public const int Tolerance = 6;

    public static void Matches(RenderedImage image, int x, int y, int expectedRed, int expectedGreen, int expectedBlue, string description)
    {
        var (red, green, blue, _) = image.GetPixel(x, y);

        Assert.IsTrue(
            Math.Abs(red - expectedRed) <= Tolerance &&
            Math.Abs(green - expectedGreen) <= Tolerance &&
            Math.Abs(blue - expectedBlue) <= Tolerance,
            $"Pixel ({x}, {y}) of the {description} is ({red}, {green}, {blue}) but ({expectedRed}, {expectedGreen}, {expectedBlue}) was expected.");
    }

    /// <summary>Asserts that two pixels hold the same color, which pins a region as untouched clear color.</summary>
    public static void SameAs(RenderedImage image, int x, int y, int referenceX, int referenceY, string description)
    {
        var (red, green, blue, _) = image.GetPixel(x, y);
        var (referenceRed, referenceGreen, referenceBlue, _) = image.GetPixel(referenceX, referenceY);

        Assert.IsTrue(
            Math.Abs(red - referenceRed) <= Tolerance &&
            Math.Abs(green - referenceGreen) <= Tolerance &&
            Math.Abs(blue - referenceBlue) <= Tolerance,
            $"Pixel ({x}, {y}) of the {description} is ({red}, {green}, {blue}) but should match ({referenceX}, {referenceY}) = ({referenceRed}, {referenceGreen}, {referenceBlue}).");
    }

    /// <summary>Asserts a dominant channel, used where an exact color would depend on the blend space.</summary>
    public static void ChannelDominant(RenderedImage image, int x, int y, char channel, string description)
    {
        var (red, green, blue, _) = image.GetPixel(x, y);
        bool dominant = channel switch
        {
            'R' => red > green && red > blue,
            'G' => green > red && green > blue,
            'B' => blue > red && blue > green,
            _ => throw new ArgumentOutOfRangeException(nameof(channel), channel, "Expected 'R', 'G' or 'B'.")
        };

        Assert.IsTrue(dominant, $"Pixel ({x}, {y}) of the {description} is ({red}, {green}, {blue}), expected {channel} to dominate.");
    }
}
