using System.Numerics;
using System.Text;

namespace Salix.Rendering;

/// <summary>A bitmap font for unshaped, left-to-right text. Owns the loaded atlas texture.</summary>
/// <remarks>LF, CR and CRLF start a new line. A missing Unicode scalar uses the '?' glyph if present and is otherwise skipped.</remarks>
public sealed partial class BitmapFont : IDisposable
{
    private static readonly Rune ReplacementGlyph = new('?');
    private readonly Texture2D _texture;
    private readonly Dictionary<Rune, BitmapGlyph> _glyphs;
    private readonly Dictionary<(Rune Left, Rune Right), float>? _kerning;

    internal BitmapFont(Texture2D texture, float ascent, float lineHeight, Dictionary<Rune, BitmapGlyph> glyphs,
        Dictionary<(Rune, Rune), float>? kerning)
    {
        _texture = texture;
        Ascent = ascent;
        LineHeight = lineHeight;
        _glyphs = glyphs;
        _kerning = kerning;
    }

    /// <summary>Distance in font pixels from the top of a line to its baseline.</summary>
    public float Ascent { get; }

    /// <summary>Distance in font pixels between consecutive baselines.</summary>
    public float LineHeight { get; }

    /// <summary>Measures the largest line advance and total line height in pixels at the given scale, not the bounds of the glyphs' ink. Empty text measures zero.</summary>
    public Vector2 Measure(string text, float scale = 1)
    {
        ArgumentNullException.ThrowIfNull(text);
        Layout layout = new(this, scale);
        foreach (Rune rune in text.EnumerateRunes()) layout.Advance(rune, out _, out _);
        return layout.Size;
    }

    /// <summary>Positions the text once for repeated drawing or inspection. The layout borrows this font.</summary>
    public TextLayout CreateLayout(string text, float scale = 1)
    {
        ArgumentNullException.ThrowIfNull(text);
        return new TextLayout(this, text, scale);
    }

    public void Dispose() => _texture.Dispose();
}
