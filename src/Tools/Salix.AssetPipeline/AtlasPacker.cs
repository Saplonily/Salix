using System.Drawing;
using System.Text;
using StbImageWriteSharp;
using ImageWriteComponents = StbImageWriteSharp.ColorComponents;

namespace Salix.AssetPipeline;

/// <summary>
/// Packs sprites or glyphs into an RGBA atlas with a one-texel extruded border per entry.
/// The sidecar names only the content rectangles, excluding their borders.
/// </summary>
internal static class AtlasPacker
{
    private const int MaxDimension = 4096;

    private static (int Width, int Height, List<(AtlasEntry Entry, int X, int Y)> Placements) Pack(AtlasEntry[] entries)
    {
        int limit = 1;
        foreach (AtlasEntry entry in entries)
        {
            limit = Math.Max(limit, entry.Width + 2);
            if (limit > MaxDimension || entry.Height + 2 > MaxDimension)
            {
                throw new InvalidDataException(SR.AtlasEntryTooLarge(entry.Name, entry.Width + 2, entry.Height + 2, MaxDimension, MaxDimension));
            }
        }

        List<(AtlasEntry, int, int)> best = new(entries.Length);
        List<(AtlasEntry, int, int)> candidate = new(entries.Length);
        int bestWidth = 0, bestHeight = 0;
        while (limit <= MaxDimension)
        {
            int nextLimit = MaxDimension + 1;
            int x = 0, y = 0, width = 1, height = 1;
            candidate.Clear();
            foreach (AtlasEntry entry in entries)
            {
                int paddedWidth = entry.Width + 2;
                if (x + paddedWidth > limit)
                {
                    // No row break can change until at least one overflowing entry fits.
                    nextLimit = Math.Min(nextLimit, x + paddedWidth);
                    x = 0;
                    y = height;
                }
                if (x == 0)
                {
                    // Tallest first: the first entry determines the shelf height.
                    height = y + entry.Height + 2;
                }
                candidate.Add((entry, x + 1, y + 1));
                x += paddedWidth;
                width = Math.Max(width, x);
            }

            if (height <= MaxDimension && (bestWidth == 0 || width * height < bestWidth * bestHeight ||
                (width * height == bestWidth * bestHeight && Math.Max(width, height) < Math.Max(bestWidth, bestHeight))))
            {
                (best, candidate) = (candidate, best);
                (bestWidth, bestHeight) = (width, height);
            }
            limit = nextLimit;
        }
        if (bestWidth == 0)
        {
            throw new InvalidDataException(SR.AtlasHeightExceeded(MaxDimension));
        }
        return (bestWidth, bestHeight, best);
    }

    internal static (int Width, int Height, Dictionary<string, Rectangle> Regions) WriteImage(
        string name, IEnumerable<AtlasEntry> entries, string directory)
    {
        var (atlasWidth, atlasHeight, placements) = Pack(entries.OrderByDescending(entry => entry.Height)
            .ThenByDescending(entry => entry.Width).ThenBy(entry => entry.Name, StringComparer.Ordinal).ToArray());
        byte[] pixels = new byte[atlasWidth * atlasHeight * 4];

        foreach ((AtlasEntry entry, int originX, int originY) in placements)
        {
            int rowBytes = entry.Width * 4;
            for (int y = -1; y <= entry.Height; y++)
            {
                int sourceY = Math.Clamp(y, 0, entry.Height - 1);
                ReadOnlySpan<byte> source = entry.Rgba.AsSpan(sourceY * rowBytes, rowBytes);
                int offset = ((originY + y) * atlasWidth + originX - 1) * 4;
                Span<byte> target = pixels.AsSpan(offset, rowBytes + 8);
                source[..4].CopyTo(target);
                source.CopyTo(target[4..]);
                source[^4..].CopyTo(target[^4..]);
            }
        }

        string pngPath = Path.Combine(directory, name + ".png");
        using (FileStream stream = File.Create(pngPath))
        {
            new ImageWriter().WritePng(pixels, atlasWidth, atlasHeight, ImageWriteComponents.RedGreenBlueAlpha, stream);
        }

        return (atlasWidth, atlasHeight, placements.ToDictionary(p => p.Entry.Name,
            p => new Rectangle(p.X, p.Y, p.Entry.Width, p.Entry.Height), StringComparer.Ordinal));
    }

    internal static string FormatRegion(Rectangle region)
        => FormattableString.Invariant($"{region.X} {region.Y} {region.Width} {region.Height}");

    public static void Write(string name, IEnumerable<AtlasEntry> entries, string directory)
    {
        var (width, height, regions) = WriteImage(name, entries, directory);
        StringBuilder text = new();
        text.AppendLine("# salix-atlas v1");
        text.AppendLine(FormattableString.Invariant($"size {width} {height}"));
        foreach ((string key, Rectangle region) in regions)
        {
            text.AppendLine($"{key} {FormatRegion(region)}");
        }

        File.WriteAllText(Path.Combine(directory, name + ".txt"), text.ToString());
        Console.WriteLine($"Wrote {name}.png ({width}x{height}, {regions.Count} entries) and {name}.txt");
    }
}
