using System.Buffers.Binary;
using System.Numerics;
using System.Text;
using static StbTrueTypeSharp.StbTrueType;

namespace Salix.AssetPipeline;

internal readonly ref struct FontKerning
{
    private const int MaxPairs = 262_144;
    private readonly ReadOnlySpan<byte> _data;
    private readonly stbtt_fontinfo _font;
    private readonly ILookup<int, int> _scalars;
    private readonly Dictionary<(int Left, int Right), int> _pairs = [];
    private readonly HashSet<(int, int)> _explicitPairs = [];
    private readonly HashSet<int> _classRows = [];

    internal FontKerning(ReadOnlySpan<byte> data, stbtt_fontinfo font, Dictionary<int, int> glyphs)
    {
        _data = data;
        _font = font;
        _scalars = glyphs.ToLookup(pair => pair.Value, pair => pair.Key);
        if (font.gpos == 0 || !ReadPairLookups()) ReadLegacyPairs();
    }

    internal void AppendTo(StringBuilder metadata, float scale)
    {
        int written = 0;
        foreach (var (pair, advance) in _pairs.OrderBy(item => item.Key))
        {
            if (advance == 0) continue;
            foreach (int left in _scalars[pair.Left])
            foreach (int right in _scalars[pair.Right])
            {
                if (++written > MaxPairs) throw new InvalidDataException(SR.FontKerningBudgetExceeded(MaxPairs));
                metadata.AppendLine(FormattableString.Invariant($"kern U+{left:X4} U+{right:X4} {advance * scale:R}"));
            }
        }
    }

    private void Add(int left, int right, int advance)
    {
        _pairs[(left, right)] = _pairs.GetValueOrDefault((left, right)) + advance;
        if (_pairs.Count > MaxPairs) throw new InvalidDataException(SR.FontKerningBudgetExceeded(MaxPairs));
    }

    private unsafe void ReadLegacyPairs()
    {
        var entries = new stbtt_kerningentry[stbtt_GetKerningTableLength(_font)];
        fixed (stbtt_kerningentry* table = entries)
        {
            stbtt_GetKerningTable(_font, table, entries.Length);
        }
        foreach (var entry in entries)
        {
            if (_scalars.Contains(entry.glyph1) && _scalars.Contains(entry.glyph2))
                Add(entry.glyph1, entry.glyph2, entry.advance);
        }
    }

    private int U16(int offset) => BinaryPrimitives.ReadUInt16BigEndian(_data[offset..]);
    private int Advance(int offset) => BinaryPrimitives.ReadInt16BigEndian(_data[offset..]);

    private bool ReadPairLookups()
    {
        int features = _font.gpos + U16(_font.gpos + 6);
        int lookups = _font.gpos + U16(_font.gpos + 8);
        SortedSet<int> indices = [];
        for (int i = 0; i < U16(features); i++)
        {
            int record = features + 2 + i * 6;
            if (!_data.Slice(record, 4).SequenceEqual("kern"u8)) continue;
            int feature = features + U16(record + 4);
            for (int j = 0; j < U16(feature + 2); j++) indices.Add(U16(feature + 4 + j * 2));
        }

        bool found = false;
        foreach (int index in indices)
        {
            int lookup = lookups + U16(lookups + 2 + index * 2);
            int type = U16(lookup);
            if (type is not (2 or 9)) continue;

            // Subtables in one lookup are alternatives; separate lookups add their advances.
            _explicitPairs.Clear();
            _classRows.Clear();
            for (int i = 0; i < U16(lookup + 4); i++)
            {
                int table = lookup + U16(lookup + 6 + i * 2);
                if (type == 9)
                {
                    if (U16(table + 2) != 2) continue;
                    table += BinaryPrimitives.ReadInt32BigEndian(_data[(table + 4)..]);
                }
                found |= ReadPairPositioning(table);
            }
        }
        return found;
    }

    private bool ReadPairPositioning(int table)
    {
        int format = U16(table);
        uint first = (uint)U16(table + 4);
        uint second = (uint)U16(table + 6);
        if (format is not (1 or 2) || (first & 4) == 0) return false;

        // Each set ValueFormat bit contributes one word; XAdvance follows XPlacement and YPlacement.
        int stride = 2 * (BitOperations.PopCount(first) + BitOperations.PopCount(second));
        int xAdvance = 2 * BitOperations.PopCount(first & 3);
        if (format == 1) ReadExplicitPairs(table, stride, xAdvance);
        else ReadClassPairs(table, stride, xAdvance);
        return true;
    }

    private unsafe void ReadExplicitPairs(int table, int stride, int xAdvance)
    {
        byte* coverage = _font.data + table + U16(table + 2);
        foreach (var group in _scalars)
        {
            int left = group.Key;
            int row = stbtt__GetCoverageIndex(coverage, left);
            if (row < 0 || _classRows.Contains(left)) continue;
            int set = table + U16(table + 10 + 2 * row);
            for (int j = 0; j < U16(set); j++)
            {
                int pair = set + 2 + j * (2 + stride);
                int right = U16(pair);
                if (_scalars.Contains(right) && _explicitPairs.Add((left, right)))
                    Add(left, right, Advance(pair + 2 + xAdvance));
            }
        }
    }

    private unsafe void ReadClassPairs(int table, int stride, int xAdvance)
    {
        byte* coverage = _font.data + table + U16(table + 2);
        byte* class1 = _font.data + table + U16(table + 8);
        byte* class2 = _font.data + table + U16(table + 10);
        Dictionary<int, List<int>> rows = [], columns = [];
        foreach (var group in _scalars)
        {
            int glyph = group.Key;
            if (stbtt__GetCoverageIndex(coverage, glyph) >= 0 && _classRows.Add(glyph))
                Group(rows, stbtt__GetGlyphClass(class1, glyph), glyph);
            Group(columns, stbtt__GetGlyphClass(class2, glyph), glyph);
        }

        // Expand only nonzero class cells, not the Cartesian product of selected characters.
        int columnCount = U16(table + 14);
        foreach (var (row, lefts) in rows)
        foreach (var (column, rights) in columns)
        {
            int value = Advance(table + 16 + (row * columnCount + column) * stride + xAdvance);
            if (value == 0) continue;
            foreach (int left in lefts)
            foreach (int right in rights)
            {
                if (!_explicitPairs.Contains((left, right))) Add(left, right, value);
            }
        }
    }

    private static void Group(Dictionary<int, List<int>> groups, int index, int glyph)
    {
        if (!groups.TryGetValue(index, out var members)) groups.Add(index, members = []);
        members.Add(glyph);
    }
}
