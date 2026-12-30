using System.Globalization;
using Salix.Resource;

namespace Salix.Rendering;

internal static class RegionMetadata
{
    internal static bool TryParse(ReadOnlySpan<string> fields, Texture2D texture, out TextureAtlasRegion region)
    {
        region = default;
        if (fields.Length != 4 || !Parse(fields[0], out int x) || !Parse(fields[1], out int y) ||
            !Parse(fields[2], out int width) || !Parse(fields[3], out int height))
        {
            return false;
        }

        region = new TextureAtlasRegion(x, y, width, height);
        return TextureRegion.Fits(region, texture.Width, texture.Height);

        static bool Parse(string field, out int value)
            => int.TryParse(field, NumberStyles.None, CultureInfo.InvariantCulture, out value);
    }
}
