namespace Salix.Tests.Graphics;

/// <summary>
/// Compares two rendered frames. Graphics backends do not produce bit-identical output, so a pixel counts as different
/// only when one of its channels deviates by more than the tolerance, and a scene fails only when more than a set share
/// of its pixels differ.
/// </summary>
internal static class ImageComparison
{
    public static ImageDifference Compare(RenderedImage expected, RenderedImage actual, int channelTolerance)
    {
        if (expected.Width != actual.Width || expected.Height != actual.Height)
        {
            throw new ArgumentException($"Cannot compare a {actual.Width}x{actual.Height} image with a {expected.Width}x{expected.Height} image.", nameof(actual));
        }

        byte[] diffPixels = new byte[actual.Pixels.Length];
        int differingPixels = 0;
        int maxDifference = 0;
        long differenceSum = 0;

        for (int index = 0; index < actual.Pixels.Length; index += 4)
        {
            int red = Math.Abs(expected.Pixels[index + 0] - actual.Pixels[index + 0]);
            int green = Math.Abs(expected.Pixels[index + 1] - actual.Pixels[index + 1]);
            int blue = Math.Abs(expected.Pixels[index + 2] - actual.Pixels[index + 2]);
            int alpha = Math.Abs(expected.Pixels[index + 3] - actual.Pixels[index + 3]);
            int pixelDifference = Math.Max(Math.Max(red, green), Math.Max(blue, alpha));

            differenceSum += red + green + blue + alpha;
            maxDifference = Math.Max(maxDifference, pixelDifference);

            if (pixelDifference > channelTolerance)
            {
                differingPixels++;
                diffPixels[index + 0] = 255;
                diffPixels[index + 1] = 0;
                diffPixels[index + 2] = 0;
            }
            else
            {
                diffPixels[index + 0] = (byte)(actual.Pixels[index + 0] / 4);
                diffPixels[index + 1] = (byte)(actual.Pixels[index + 1] / 4);
                diffPixels[index + 2] = (byte)(actual.Pixels[index + 2] / 4);
            }

            diffPixels[index + 3] = 255;
        }

        double meanDifference = differenceSum / (double)(actual.Width * actual.Height * 4);
        return new ImageDifference(actual.Width, actual.Height, differingPixels, maxDifference, meanDifference, new RenderedImage(actual.Width, actual.Height, diffPixels));
    }
}
