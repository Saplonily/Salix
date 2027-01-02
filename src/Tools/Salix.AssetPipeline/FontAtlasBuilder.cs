using System.Buffers.Binary;
using System.Text;
using static StbTrueTypeSharp.StbTrueType;

namespace Salix.AssetPipeline;

internal static class FontAtlasBuilder
{
    private const int MaxFontBytes = 64 * 1024 * 1024;
    private const int MaxBitmapDimension = 4096;
    private const int MaxBitmapPixels = 16 * 1024 * 1024;

    internal static unsafe void Write(string key, string outputDirectory, FontSource[] sources, int pixelSize,
        SortedSet<int> remaining, bool kerning)
    {
        List<AtlasEntry> entries = [];
        SortedDictionary<int, (string Name, float Advance, int Left, float Top)> glyphs = [];
        StringBuilder kernRows = new();
        int bitmapPixels = 0;
        float above = 0, below = 0;
        foreach (FontSource source in sources)
        {
            byte[] fontBytes = ReadFont(source.Path);
            int fontOffset = GetFontOffset(fontBytes, source.Path);
            fixed (byte* data = fontBytes)
            {
                using stbtt_fontinfo font = new();
                if (stbtt_InitFont(font, data, fontOffset) == 0)
                {
                    throw new InvalidDataException(SR.FontOutlinesUnsupported(source.Path));
                }

                int ascent, descent, lineGap;
                stbtt_GetFontVMetrics(font, &ascent, &descent, &lineGap);
                int lineHeight = ascent - descent + lineGap;
                if (ascent <= descent || lineHeight <= 0)
                {
                    throw new InvalidDataException(SR.FontVerticalMetricsInvalid(source.Path));
                }

                float scale = stbtt_ScaleForPixelHeight(font, pixelSize) * source.Scale;
                float baseline = ascent * scale - source.BaselineOffset;
                above = Math.Max(above, baseline);
                below = Math.Max(below, lineHeight * scale - baseline);
                if (scale <= 0 || !float.IsFinite(above + below))
                {
                    throw new InvalidDataException(SR.FontVerticalMetricsInvalid(source.Path));
                }

                Dictionary<int, int> chosen = [];
                foreach (int scalar in remaining)
                {
                    int glyph = stbtt_FindGlyphIndex(font, scalar);
                    if (glyph == 0)
                    {
                        continue;
                    }

                    chosen.Add(scalar, glyph);
                    AddGlyph(font, scalar, glyph, scale, source.BaselineOffset);
                }
                remaining.ExceptWith(chosen.Keys);
                if (kerning && chosen.Count != 0)
                {
                    new FontKerning(fontBytes, font, chosen).AppendTo(kernRows, scale);
                }
            }
        }

        if (remaining.Count > 0)
        {
            const int sampleSize = 16;
            string sample = string.Join(", ", remaining.Take(sampleSize).Select(scalar => $"U+{scalar:X4}"));
            string message = SR.FontGlyphsMissing(remaining.Count, remaining.Count > sampleSize ? sample + ", ..." : sample);
            Console.Error.WriteLine($"{key}: warning SALIX002: {message}");
        }

        string outputName = Path.GetFileName(key);
        var regions = AtlasPacker.WriteImage(outputName, entries, outputDirectory).Regions;
        StringBuilder metadata = new();
        metadata.AppendLine("# salix-font v3");
        metadata.AppendLine(FormattableString.Invariant($"metrics {above:R} {above + below:R}"));
        foreach (var glyph in glyphs.Values)
        {
            metadata.Append(FormattableString.Invariant($"{glyph.Name} {glyph.Advance:R} {glyph.Left} {glyph.Top:R}"));
            if (regions.TryGetValue(glyph.Name, out var region))
            {
                metadata.Append(' ').Append(AtlasPacker.FormatRegion(region));
            }
            metadata.AppendLine();
        }
        metadata.Append(kernRows);
        File.WriteAllText(Path.Combine(outputDirectory, outputName + ".font"), metadata.ToString());

        void AddGlyph(stbtt_fontinfo font, int scalar, int glyph, float scale, float baselineOffset)
        {
            string name = FormattableString.Invariant($"U+{scalar:X4}");
            // Even a one-unit outline would exceed the atlas; avoid overflowing stb's integer box.
            if (scale > MaxBitmapDimension)
            {
                throw new InvalidDataException(SR.FontAtlasBudgetExceeded(name));
            }

            int advance, left, top, right, bottom;
            stbtt_GetGlyphHMetrics(font, glyph, &advance, null);
            stbtt_GetGlyphBitmapBox(font, glyph, scale, scale, &left, &top, &right, &bottom);
            glyphs.Add(scalar, (name, advance * scale, left, top + baselineOffset));

            int width = right - left;
            int height = bottom - top;
            if (width <= 0 || height <= 0)
            {
                return;
            }
            if (width > MaxBitmapDimension || height > MaxBitmapDimension || bitmapPixels + width * height > MaxBitmapPixels)
            {
                throw new InvalidDataException(SR.FontAtlasBudgetExceeded(name));
            }
            bitmapPixels += width * height;
            entries.Add(Rasterize(font, glyph, scale, name, width, height));
        }
    }

    private static byte[] ReadFont(string fontPath)
    {
        using FileStream stream = File.OpenRead(fontPath);
        if (stream.Length > MaxFontBytes)
        {
            throw new InvalidDataException(SR.FontFileSizeExceeded(fontPath, MaxFontBytes / 1024 / 1024));
        }
        byte[] bytes = new byte[(int)stream.Length];
        stream.ReadExactly(bytes);
        return bytes;
    }

    private static unsafe AtlasEntry Rasterize(stbtt_fontinfo font, int glyph, float scale, string name, int width, int height)
    {
        byte[] coverage = new byte[width * height];
        fixed (byte* pixels = coverage)
        {
            stbtt_MakeGlyphBitmap(font, pixels, width, height, width, scale, scale, glyph);
        }

        byte[] rgba = new byte[coverage.Length * 4];
        Array.Fill(rgba, (byte)255);
        for (int i = 0; i < coverage.Length; i++)
        {
            rgba[i * 4 + 3] = coverage[i];
        }
        return new AtlasEntry(name, width, height, rgba);
    }

    // Check the SFNT directory before passing a pointer to stb; font table contents must come from a trusted source.
    private static int GetFontOffset(ReadOnlySpan<byte> font, string path)
    {
        InvalidDataException InvalidFont() => new(SR.OpenTypeDirectoryInvalid(path));

        if (font.Length < 12)
        {
            throw InvalidFont();
        }

        int offset = 0;
        if (font[..4].SequenceEqual("ttcf"u8))
        {
            if (font.Length < 16 || BinaryPrimitives.ReadUInt32BigEndian(font[8..]) == 0)
            {
                throw InvalidFont();
            }

            uint firstFace = BinaryPrimitives.ReadUInt32BigEndian(font[12..]);
            if (firstFace > font.Length - 12)
            {
                throw InvalidFont();
            }

            offset = (int)firstFace;
        }

        ReadOnlySpan<byte> directory = font[offset..];
        uint signature = BinaryPrimitives.ReadUInt32BigEndian(directory);
        if (signature is not (0x00010000 or 0x4F54544F or 0x74727565)) // TrueType, OTTO, or true.
        {
            throw InvalidFont();
        }

        int tableCount = BinaryPrimitives.ReadUInt16BigEndian(directory[4..]);
        if (tableCount == 0 || 12 + 16 * tableCount > directory.Length)
        {
            throw InvalidFont();
        }

        for (int i = 0; i < tableCount; i++)
        {
            ReadOnlySpan<byte> record = directory[(12 + 16 * i)..];
            uint tableOffset = BinaryPrimitives.ReadUInt32BigEndian(record[8..]);
            uint tableLength = BinaryPrimitives.ReadUInt32BigEndian(record[12..]);
            if (tableOffset > font.Length || tableLength > font.Length - tableOffset)
            {
                throw InvalidFont();
            }
        }

        return offset;
    }
}
