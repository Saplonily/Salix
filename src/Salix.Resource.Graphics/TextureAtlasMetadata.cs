namespace Salix.Resource;

/// <summary>
/// Parses the text sidecar written by the offline atlas generator (<c># salix-atlas v1</c> header, an optional
/// <c>size</c> line, then one <c>name x y w h</c> line per region). The parser is pure so the same logic is testable
/// without a rendering device and remains the single source of truth for the atlas text format.
/// </summary>
public static class TextureAtlasMetadata
{
    /// <summary>Parses region definitions from atlas sidecar text.</summary>
    /// <exception cref="InvalidDataException">The text is missing its header or a region line is malformed.</exception>
    public static Dictionary<string, TextureAtlasRegion> Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        Dictionary<string, TextureAtlasRegion> regions = new(StringComparer.Ordinal);
        bool sawHeader = false;

        foreach (string rawLine in text.Split('\n'))
        {
            string line = rawLine.Trim();

            if (line.Length == 0)
            {
                continue;
            }

            if (line.StartsWith('#'))
            {
                if (line.StartsWith("# salix-atlas", StringComparison.Ordinal))
                {
                    sawHeader = true;
                }

                continue;
            }

            if (!sawHeader)
            {
                throw new InvalidDataException(SR.AtlasSidecarInvalid("the first content line must follow a '# salix-atlas' header"));
            }

            if (line.StartsWith("size ", StringComparison.Ordinal))
            {
                // The size line is informational; region coordinates are read from the decoded texture dimensions.
                continue;
            }

            string[] parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);

            if (parts.Length != 5
                || !int.TryParse(parts[1], out int x)
                || !int.TryParse(parts[2], out int y)
                || !int.TryParse(parts[3], out int width)
                || !int.TryParse(parts[4], out int height))
            {
                throw new InvalidDataException(SR.AtlasSidecarInvalid($"bad region line '{line}'"));
            }

            regions[parts[0]] = new TextureAtlasRegion(x, y, width, height);
        }

        if (!sawHeader)
        {
            throw new InvalidDataException(SR.AtlasSidecarInvalid("the sidecar is empty or has no '# salix-atlas' header"));
        }

        return regions;
    }
}
