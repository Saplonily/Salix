using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using System.Runtime.InteropServices;

namespace Salix;

/// <summary>Represents an RGBA color using four floating-point components.</summary>
[DebuggerDisplay("RGBA: ({R}, {G}, {B}, {A})")]
[StructLayout(LayoutKind.Sequential)]
public partial struct Color : IEquatable<Color>
{
    public float R;
    public float G;
    public float B;
    public float A;

    public Color(float r, float g, float b, float a = 1)
        => (R, G, B, A) = (r, g, b, a);

    public Color(Color color, float alpha)
        => (R, G, B, A) = (color.R, color.G, color.B, alpha);

    public static Color Transparent => Known.Transparent;
    public static Color Black => Known.Black;
    public static Color White => Known.White;
    public static Color One => White;

    public static bool operator ==(Color left, Color right)
        => left.Equals(right);

    public static bool operator !=(Color left, Color right)
        => !left.Equals(right);

    public static Color operator +(Color left, Color right)
        => new(left.R + right.R, left.G + right.G, left.B + right.B, left.A + right.A);

    public static Color operator -(Color left, Color right)
        => new(left.R - right.R, left.G - right.G, left.B - right.B, left.A - right.A);

    public static Color operator *(Color left, Color right)
        => new(left.R * right.R, left.G * right.G, left.B * right.B, left.A * right.A);

    public static Color operator *(Color color, float scalar)
        => new(color.R * scalar, color.G * scalar, color.B * scalar, color.A * scalar);

    public static Color operator *(float scalar, Color color)
        => color * scalar;

    public static Color operator /(Color color, float scalar)
        => new(color.R / scalar, color.G / scalar, color.B / scalar, color.A / scalar);

    public readonly bool Equals(Color other)
        => R == other.R && G == other.G && B == other.B && A == other.A;

    public readonly override bool Equals(object? obj)
        => obj is Color color && Equals(color);

    public readonly override int GetHashCode()
        => HashCode.Combine(R, G, B, A);

    public readonly void Deconstruct(out float r, out float g, out float b, out float a)
        => (r, g, b, a) = (R, G, B, A);

    public readonly void Deconstruct(out float r, out float g, out float b)
        => (r, g, b) = (R, G, B);

    public readonly override string ToString()
        => string.Create(CultureInfo.InvariantCulture, $"({R:F2}, {G:F2}, {B:F2}, {A:F2})");

    public readonly Vector4 ToVector4()
        => new(R, G, B, A);

    public static Color FromVector4(Vector4 value)
        => new(value.X, value.Y, value.Z, value.W);

    public static Color FromRgba(float r, float g, float b, float a = 1)
        => new(r, g, b, a);

    public static Color FromRgba(byte r, byte g, byte b, byte a = byte.MaxValue)
        => new(r / 255f, g / 255f, b / 255f, a / 255f);

    public static Color FromRgba(uint packed)
        => FromRgba((byte)(packed >> 24), (byte)(packed >> 16), (byte)(packed >> 8), (byte)packed);

    public static Color FromNonPremultiplied(byte r, byte g, byte b, byte a = byte.MaxValue)
    {
        float alpha = a / 255f;
        return new(r / 255f * alpha, g / 255f * alpha, b / 255f * alpha, alpha);
    }

    public static Color FromNonPremultiplied(Vector4 value)
        => new(value.X * value.W, value.Y * value.W, value.Z * value.W, value.W);

    public static Color FromSrgb(byte r, byte g, byte b, byte a = byte.MaxValue)
        => FromRgba(r, g, b, a).SrgbToLinear();

    public static Color FromSrgb(uint packed)
        => FromRgba(packed).SrgbToLinear();

    public readonly uint ToRgba()
        => ((uint)ToByte(R) << 24) | ((uint)ToByte(G) << 16) | ((uint)ToByte(B) << 8) | ToByte(A);

    public static Color Lerp(Color from, Color to, float weight)
        => new(float.Lerp(from.R, to.R, weight), float.Lerp(from.G, to.G, weight),
            float.Lerp(from.B, to.B, weight), float.Lerp(from.A, to.A, weight));

    public static Color FromHsv(float hue, float saturation, float value, float alpha = 1)
    {
        hue = (hue * 6) % 6;
        int sector = (int)hue;
        float fraction = hue - sector;
        float p = value * (1 - saturation);
        float q = value * (1 - saturation * fraction);
        float t = value * (1 - saturation * (1 - fraction));

        return sector switch
        {
            0 => new(value, t, p, alpha),
            1 => new(q, value, p, alpha),
            2 => new(p, value, t, alpha),
            3 => new(p, q, value, alpha),
            4 => new(t, p, value, alpha),
            _ => new(value, p, q, alpha)
        };
    }

    public readonly Color Inverted()
        => new(1 - R, 1 - G, 1 - B, A);

    public readonly Color Darkened(float amount)
        => new(R * (1 - amount), G * (1 - amount), B * (1 - amount), A);

    public readonly Color Lightened(float amount)
        => new(R + (1 - R) * amount, G + (1 - G) * amount, B + (1 - B) * amount, A);

    public readonly Color Clamp(Color min, Color max)
        => new(Math.Clamp(R, min.R, max.R), Math.Clamp(G, min.G, max.G),
            Math.Clamp(B, min.B, max.B), Math.Clamp(A, min.A, max.A));

    public readonly Color Blended(Color over)
    {
        float alpha = over.A + A * (1 - over.A);
        if (alpha == 0)
        {
            return Transparent;
        }

        float weight = A * (1 - over.A);
        return new((over.R * over.A + R * weight) / alpha,
            (over.G * over.A + G * weight) / alpha,
            (over.B * over.A + B * weight) / alpha,
            alpha);
    }

    public readonly float GetLuminance()
        => 0.2126f * R + 0.7152f * G + 0.0722f * B;

    public readonly Color SrgbToLinear()
        => new(DecodeSrgb(R), DecodeSrgb(G), DecodeSrgb(B), A);

    public readonly Color LinearToSrgb()
        => new(EncodeSrgb(R), EncodeSrgb(G), EncodeSrgb(B), A);

    public readonly string ToHexString(bool includeAlpha = true)
    {
        return string.Create(includeAlpha ? 8 : 6, this, static (hex, color) =>
        {
            WriteHex(hex, 0, ToByte(color.R));
            WriteHex(hex, 2, ToByte(color.G));
            WriteHex(hex, 4, ToByte(color.B));
            if (hex.Length == 8)
            {
                WriteHex(hex, 6, ToByte(color.A));
            }
        });
    }

    public static Color FromHexString(string hex)
    {
        ArgumentNullException.ThrowIfNull(hex);
        return FromHexString(hex.AsSpan());
    }

    public static Color FromHexString(ReadOnlySpan<char> hex)
    {
        if (hex.Length is not (6 or 8) ||
            !TryReadHex(hex, 0, out byte red) ||
            !TryReadHex(hex, 2, out byte green) ||
            !TryReadHex(hex, 4, out byte blue) ||
            (hex.Length == 8 && !TryReadHex(hex, 6, out _)))
        {
            throw new FormatException(SR.InvalidHexColor);
        }

        byte alpha = byte.MaxValue;
        if (hex.Length == 8)
        {
            TryReadHex(hex, 6, out alpha);
        }

        return FromRgba(red, green, blue, alpha);
    }

    public readonly string ToHtml(bool includeAlpha = true)
        => string.Concat("#", ToHexString(includeAlpha));

    public static Color FromHtml(string html)
    {
        ArgumentNullException.ThrowIfNull(html);
        return FromHtml(html.AsSpan());
    }

    public static Color FromHtml(ReadOnlySpan<char> html)
    {
        if (!TryParseHtml(html, out Color color))
        {
            throw new FormatException(SR.InvalidHtmlColor);
        }

        return color;
    }

    public static bool TryParseHtml(string? html, out Color color)
    {
        color = default;
        return html is not null && TryParseHtml(html.AsSpan(), out color);
    }

    public static bool TryParseHtml(ReadOnlySpan<char> html, out Color color)
    {
        color = default;
        ReadOnlySpan<char> digits = html;
        if (digits.StartsWith('#'))
        {
            digits = digits[1..];
        }

        if (digits.Length is 3 or 4)
        {
            Span<byte> channels = stackalloc byte[4] { 0, 0, 0, byte.MaxValue };
            for (int i = 0; i < digits.Length; i++)
            {
                if (!byte.TryParse(digits.Slice(i, 1), NumberStyles.HexNumber,
                    CultureInfo.InvariantCulture, out byte nibble))
                {
                    return false;
                }

                channels[i] = (byte)(nibble * 17);
            }

            color = FromRgba(channels[0], channels[1], channels[2], channels[3]);
            return true;
        }

        if (digits.Length is not (6 or 8))
        {
            return false;
        }

        Span<byte> rgba = stackalloc byte[4] { 0, 0, 0, byte.MaxValue };
        for (int i = 0; i < digits.Length / 2; i++)
        {
            if (!byte.TryParse(digits.Slice(i * 2, 2), NumberStyles.HexNumber,
                CultureInfo.InvariantCulture, out rgba[i]))
            {
                return false;
            }
        }

        color = FromRgba(rgba[0], rgba[1], rgba[2], rgba[3]);
        return true;
    }

    private static byte ToByte(float value)
        => (byte)MathF.Round(Math.Clamp(value, 0, 1) * 255);

    private static void WriteHex(Span<char> destination, int offset, byte value)
    {
        const string digits = "0123456789ABCDEF";
        destination[offset] = digits[value >> 4];
        destination[offset + 1] = digits[value & 0x0F];
    }

    private static bool TryReadHex(ReadOnlySpan<char> source, int offset, out byte value)
        => byte.TryParse(source.Slice(offset, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out value);

    public static float DecodeSrgb(float value)
        => (float)DecodeSrgb((double)value);

    public static float EncodeSrgb(float value)
        => (float)EncodeSrgb((double)value);

    public static double DecodeSrgb(double value)
        => value <= 0.04045
            ? value / 12.92
            : Math.Pow((value + 0.055) / 1.055, 2.4);

    public static double EncodeSrgb(double value)
        => value <= 0.0031308
            ? value * 12.92
            : 1.055 * Math.Pow(value, 1 / 2.4) - 0.055;
}
