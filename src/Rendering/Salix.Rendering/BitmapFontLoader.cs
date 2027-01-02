using System.Globalization;
using System.Numerics;
using System.Text;
using Salix.IO;
using Salix.Resource;

namespace Salix.Rendering;

/// <summary>Builds a bitmap font from linear glyph coverage, atlas regions and UTF-8 metrics.</summary>
public sealed class BitmapFontLoader
{
    private readonly Texture2DLoader _textureLoader;

    public BitmapFontLoader(RenderingDevice device)
    {
        _textureLoader = new(device, new PngImageDecoder(DataFormat.R8G8B8A8Unorm));
    }

    public BitmapFont Load<TKey>(TKey key, IBlobSource<(TKey Key, BitmapFontPart Part)> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        string metadata = Encoding.UTF8.GetString(source.ReadAllBytes((key, BitmapFontPart.Metadata)));
        Texture2D texture = _textureLoader.Load((key, BitmapFontPart.Image), source);
        try
        {
            return ReadFont(texture, metadata);
        }
        catch
        {
            texture.Dispose();
            throw;
        }
    }

    private static BitmapFont ReadFont(Texture2D texture, string metadata)
    {
        using StringReader reader = new(metadata);
        string? header = reader.ReadLine()?.TrimStart('\uFEFF').Trim();
        if (header is not ("# salix-font v2" or "# salix-font v3"))
        {
            throw new InvalidDataException(SR.FontHeaderInvalid);
        }

        string[] metrics = SplitFields(reader.ReadLine() ?? string.Empty);
        if (metrics.Length != 3 || metrics[0] != "metrics"
            || !TryReadNumber(metrics[1], out float ascent)
            || !TryReadNumber(metrics[2], out float lineHeight) || lineHeight <= 0)
        {
            throw new InvalidDataException(SR.FontMetricsInvalid);
        }

        Dictionary<Rune, BitmapGlyph> glyphs = [];
        Dictionary<(Rune, Rune), float>? kerning = null;
        int lineNumber = 2;
        while (reader.ReadLine() is string rawLine)
        {
            lineNumber++;
            string line = rawLine.Trim();
            if (line.Length == 0 || line.StartsWith('#'))
            {
                continue;
            }

            string[] fields = SplitFields(line);
            if (header == "# salix-font v3" && fields[0] == "kern")
            {
                kerning ??= [];
                if (fields.Length != 4 || !TryReadRune(fields[1], out Rune left) || !TryReadRune(fields[2], out Rune right)
                    || !glyphs.ContainsKey(left) || !glyphs.ContainsKey(right)
                    || !TryReadNumber(fields[3], out float adjustment) || !kerning.TryAdd((left, right), adjustment))
                {
                    throw new InvalidDataException(SR.FontKerningInvalid(lineNumber, line));
                }
                continue;
            }

            if (fields.Length is not (4 or 8) || !TryReadRune(fields[0], out Rune rune)
                || !TryReadNumber(fields[1], out float advance)
                || !TryReadNumber(fields[2], out float offsetX)
                || !TryReadNumber(fields[3], out float offsetY))
            {
                throw new InvalidDataException(SR.FontGlyphInvalid(lineNumber, line));
            }

            TextureRegion? region = null;
            if (fields.Length == 8)
            {
                if (!RegionMetadata.TryParse(fields.AsSpan(4), texture, out var rectangle))
                {
                    throw new InvalidDataException(SR.FontGlyphInvalid(lineNumber, line));
                }
                region = new TextureRegion(texture, rectangle);
            }
            if (!glyphs.TryAdd(rune, new BitmapGlyph(advance, new Vector2(offsetX, offsetY), region)))
            {
                throw new InvalidDataException(SR.FontGlyphDuplicate(lineNumber, fields[0]));
            }
        }

        return new BitmapFont(texture, ascent, lineHeight, glyphs, kerning);
    }

    private static bool TryReadRune(string text, out Rune rune)
    {
        rune = default;
        return text.StartsWith("U+", StringComparison.Ordinal)
            && int.TryParse(text.AsSpan(2), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out int scalar)
            && Rune.TryCreate(scalar, out rune);
    }

    private static string[] SplitFields(string line) => line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

    private static bool TryReadNumber(string text, out float value)
        => float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && float.IsFinite(value);
}
