using System.Drawing;
using System.Numerics;

namespace Salix.Rendering;

internal static class PixelBounds
{
    internal static bool FitsInside(Rectangle area, int width, int height)
        => area.Width > 0 && area.Height > 0 && area.X >= 0 && area.Y >= 0 &&
            (long)area.X + area.Width <= width && (long)area.Y + area.Height <= height;

    internal static Rectangle Clip(Rectangle bounds, Vector2 a, Vector2 b)
    {
        int left = Quantize(MathF.Min(a.X, b.X), bounds.Left, bounds.Right);
        int top = Quantize(MathF.Min(a.Y, b.Y), bounds.Top, bounds.Bottom);
        int right = Quantize(MathF.Max(a.X, b.X), bounds.Left, bounds.Right);
        int bottom = Quantize(MathF.Max(a.Y, b.Y), bounds.Top, bounds.Bottom);
        return Rectangle.FromLTRB(left, top, right, bottom);

        static int Quantize(float edge, int minimum, int maximum)
            => (int)Math.Clamp(Math.Ceiling((double)edge - 0.5), minimum, maximum);
    }
}
