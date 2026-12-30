using StbImageSharp;
using StbImageWriteSharp;

namespace Salix.Tests.Graphics;

/// <summary>RGBA8 frame used by the visual tests. Decoding and encoding are delegated to StbImage.</summary>
internal sealed class RenderedImage
{
    public RenderedImage(int width, int height, byte[] rgbaPixels)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);

        if (rgbaPixels.Length != width * height * 4)
        {
            throw new ArgumentException($"Expected {width * height * 4} RGBA bytes for a {width}x{height} image, got {rgbaPixels.Length}.", nameof(rgbaPixels));
        }

        Width = width;
        Height = height;
        Pixels = rgbaPixels;
    }

    public int Width { get; }

    public int Height { get; }

    public byte[] Pixels { get; }

    public static RenderedImage Load(string path)
    {
        ImageResult result = ImageResult.FromMemory(File.ReadAllBytes(path), StbImageSharp.ColorComponents.RedGreenBlueAlpha);
        return new RenderedImage(result.Width, result.Height, result.Data);
    }

    public void Save(string path)
    {
        string? directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        using FileStream stream = File.Create(path);
        new ImageWriter().WritePng(Pixels, Width, Height, StbImageWriteSharp.ColorComponents.RedGreenBlueAlpha, stream);
    }

    public (byte Red, byte Green, byte Blue, byte Alpha) GetPixel(int x, int y)
    {
        int offset = ((y * Width) + x) * 4;
        return (Pixels[offset + 0], Pixels[offset + 1], Pixels[offset + 2], Pixels[offset + 3]);
    }
}
