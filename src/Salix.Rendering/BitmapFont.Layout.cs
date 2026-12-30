using System.Drawing;
using System.Numerics;
using System.Text;

namespace Salix.Rendering;

public sealed partial class BitmapFont
{
    internal struct Layout
    {
        private readonly BitmapFont _font;
        private readonly float _scale;
        private Rune? _previous;
        private float _advance;
        private float _width;
        private int _lineCount;
        private bool _afterCarriageReturn;

        internal Layout(BitmapFont font, float scale)
        {
            if (!float.IsFinite(scale) || scale <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(scale), SR.TextScaleInvalid);
            }
            _font = font;
            _scale = scale;
        }

        private readonly float LineTop => Math.Max(0, _lineCount - 1) * _font.LineHeight;
        internal readonly float Baseline => (LineTop + _font.Ascent) * _scale;
        internal readonly Vector2 EndOffset => new Vector2(_advance, LineTop) * _scale;
        internal readonly Vector2 Size => new(MathF.Max(_width, _advance) * _scale, _lineCount * _font.LineHeight * _scale);
        internal RectangleF InkBounds { readonly get; private set; }

        internal readonly bool StartsNewLine(Rune rune) => rune.Value == '\r' || (rune.Value == '\n' && !_afterCarriageReturn);

        internal void NewLine()
        {
            _width = MathF.Max(_width, _advance);
            _advance = 0;
            _previous = null;
            _afterCarriageReturn = false;
            _lineCount = Math.Max(1, _lineCount) + 1;
        }

        internal bool Advance(Rune rune, out BitmapGlyph glyph, out float penX)
        {
            glyph = default;
            penX = 0;
            if (rune.Value is '\r' or '\n')
            {
                if (StartsNewLine(rune)) NewLine();
                _afterCarriageReturn = rune.Value == '\r';
                return false;
            }

            _afterCarriageReturn = false;
            if (_lineCount == 0) _lineCount = 1;
            if (!_font._glyphs.TryGetValue(rune, out glyph))
            {
                rune = ReplacementGlyph;
                if (!_font._glyphs.TryGetValue(rune, out glyph))
                {
                    _previous = null;
                    return false;
                }
            }

            if (_font._kerning is not null && _previous is Rune previous)
                _advance += _font._kerning.GetValueOrDefault((previous, rune));
            _previous = rune;
            penX = _advance;
            _advance += glyph.Advance;
            return true;
        }

        internal bool TryPlace(Rune rune, int index, out TextGlyph result)
        {
            if (!Advance(rune, out var glyph, out float penX) || glyph.Region is not TextureRegion region)
            {
                result = default;
                return false;
            }

            Vector2 position = (new Vector2(penX, LineTop + _font.Ascent) + glyph.Offset) * _scale;
            result = new TextGlyph(index, rune.Utf16SequenceLength, position, region.Size * _scale, region);
            RectangleF bounds = new(position.X, position.Y, result.Size.X, result.Size.Y);
            InkBounds = InkBounds.IsEmpty ? bounds : RectangleF.Union(InkBounds, bounds);
            return true;
        }
    }
}
