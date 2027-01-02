using System.Drawing;

namespace Salix.Android;

internal static class AndroidSafeArea
{
    internal static Rectangle ToSurface(Rectangle windowSafeArea, Rectangle view, int width, int height)
    {
        // Parent layouts may have already inset the view. Round the remaining overlap inward.
        Rectangle bounds = Rectangle.Intersect(windowSafeArea, view);
        if (bounds.Width <= 0 || bounds.Height <= 0) return Rectangle.Empty;
        int left = (int)Math.Ceiling((bounds.Left - view.Left) * (double)width / view.Width);
        int top = (int)Math.Ceiling((bounds.Top - view.Top) * (double)height / view.Height);
        int right = (int)Math.Floor((bounds.Right - view.Left) * (double)width / view.Width);
        int bottom = (int)Math.Floor((bounds.Bottom - view.Top) * (double)height / view.Height);
        return left < right && top < bottom ? Rectangle.FromLTRB(left, top, right, bottom) : Rectangle.Empty;
    }
}
