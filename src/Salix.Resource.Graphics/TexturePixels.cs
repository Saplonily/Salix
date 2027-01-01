namespace Salix.Resource;

/// <summary>Pixel conversions for texture creation and updates.</summary>
public static class TexturePixels
{
    /// <summary>Premultiplies the RGB channels of tightly packed straight RGBA8 pixels in place, leaving alpha unchanged.</summary>
    /// <remarks>RGB is multiplied in linear space and stored in the original encoding. Alpha is always linear.</remarks>
    /// <exception cref="ArgumentOutOfRangeException">The format is not RGBA8 UNorm or RGBA8 sRGB.</exception>
    /// <exception cref="ArgumentException">The span contains an incomplete pixel.</exception>
    public static void PremultiplyAlpha(Span<byte> pixels, DataFormat format)
    {
        if (format is not (DataFormat.R8G8B8A8Srgb or DataFormat.R8G8B8A8Unorm))
        {
            throw new ArgumentOutOfRangeException(nameof(format), format, SR.PremultiplyFormatUnsupported);
        }

        if (pixels.Length % 4 != 0)
        {
            throw new ArgumentException(SR.IncompleteRgbaPixel, nameof(pixels));
        }

        for (int i = 0; i < pixels.Length; i += 4)
        {
            byte alpha = pixels[i + 3];
            if (alpha == 255)
            {
                continue;
            }

            if (alpha == 0)
            {
                pixels.Slice(i, 3).Clear();
                continue;
            }

            for (int channel = i; channel < i + 3; channel++)
            {
                byte value = pixels[channel];
                pixels[channel] = format == DataFormat.R8G8B8A8Srgb
                    ? PremultiplySrgb(value, alpha)
                    : (byte)((value * alpha + 127) / 255);
            }
        }
    }

    private static byte PremultiplySrgb(byte value, byte alpha)
    {
        double srgb = value / 255.0;
        double linear = srgb <= 0.04045 ? srgb / 12.92 : Math.Pow((srgb + 0.055) / 1.055, 2.4);
        linear *= alpha / 255.0;
        double encoded = linear <= 0.0031308 ? 12.92 * linear : 1.055 * Math.Pow(linear, 1 / 2.4) - 0.055;
        return (byte)Math.Round(encoded * 255);
    }
}
