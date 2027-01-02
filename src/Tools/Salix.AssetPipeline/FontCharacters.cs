using System.Globalization;
using System.Text;

namespace Salix.AssetPipeline;

internal static class FontCharacters
{
    private const int MaxSelectedScalars = 16_384;
    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: true, throwOnInvalidBytes: true);

    internal static SortedSet<int> Select(string[] ranges, string characters, string[] files)
    {
        SortedSet<int> scalars = [];
        foreach (string range in ranges)
        {
            ReadOnlySpan<char> text = range.AsSpan();
            int dash = text.IndexOf('-');
            ReadOnlySpan<char> first = dash < 0 ? text : text[..dash];
            ReadOnlySpan<char> last = dash < 0 ? text : text[(dash + 1)..];
            if (!TryParseScalar(first, out int start) || !TryParseScalar(last, out int end) || start > end)
            {
                throw new InvalidDataException(SR.UnicodeRangeInvalid(range));
            }

            for (int scalar = start; scalar <= end; scalar++)
            {
                if (Rune.IsValid(scalar))
                {
                    Add(scalar);
                }
            }
        }

        AddText(characters.AsSpan().TrimStart('\uFEFF'));
        foreach (string file in files)
        {
            try
            {
                using StreamReader reader = new(file, Utf8, detectEncodingFromByteOrderMarks: false);
                while (reader.ReadLine() is string line)
                {
                    AddText(line);
                }
            }
            catch (DecoderFallbackException error)
            {
                throw new InvalidDataException(SR.FontCharacterFileInvalid(file), error);
            }
        }
        if (scalars.Count == 0)
        {
            throw new InvalidDataException(SR.UnicodeSelectionRequired);
        }
        return scalars;

        void AddText(ReadOnlySpan<char> text)
        {
            foreach (Rune rune in text.EnumerateRunes())
            {
                if (rune.Value is not ('\r' or '\n'))
                {
                    Add(rune.Value);
                }
            }
        }

        void Add(int scalar)
        {
            if (scalars.Add(scalar) && scalars.Count > MaxSelectedScalars)
            {
                throw new InvalidDataException(SR.UnicodeRangeCountExceeded(MaxSelectedScalars));
            }
        }
    }

    private static bool TryParseScalar(ReadOnlySpan<char> text, out int scalar)
    {
        scalar = 0;
        return text.Length is >= 3 and <= 8 && text.StartsWith("U+", StringComparison.OrdinalIgnoreCase) &&
            int.TryParse(text[2..], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out scalar) && Rune.IsValid(scalar);
    }
}
