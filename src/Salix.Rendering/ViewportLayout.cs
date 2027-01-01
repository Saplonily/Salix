using System.Drawing;
using System.Numerics;

namespace Salix.Rendering;

/// <summary>Maps a fixed design resolution into a rectangle of target pixels.</summary>
public readonly struct ViewportLayout
{
    private ViewportLayout(Rectangle output, Vector2 scale, Vector2 origin, Rectangle clipBounds)
    {
        OutputBounds = output;
        Transform = new Matrix3x2(scale.X, 0, 0, scale.Y, origin.X, origin.Y);
        ClipBounds = clipBounds;
    }

    internal Rectangle OutputBounds { get; }

    /// <summary>Maps logical coordinates to absolute target pixels, including the output offset.</summary>
    public Matrix3x2 Transform { get; }

    /// <summary>Maps absolute target pixels to logical coordinates without clipping.</summary>
    public Matrix3x2 InverseTransform
    {
        get
        {
            RequireInitialized();
            Vector2 scale = new(Transform.M11, Transform.M22);
            Vector2 translation = -Transform.Translation / scale;
            return new Matrix3x2(1 / scale.X, 0, 0, 1 / scale.Y, translation.X, translation.Y);
        }
    }

    /// <summary>The half-open target pixel region available for drawing and hit testing.</summary>
    public Rectangle ClipBounds { get; }

    public static ViewportLayout Fit(int designWidth, int designHeight, int width, int height)
        => Fit(designWidth, designHeight, new Rectangle(0, 0, width, height));

    /// <summary>Centers the entire design at the largest uniform scale that fits the output.</summary>
    public static ViewportLayout Fit(int designWidth, int designHeight, Rectangle output)
    {
        Validate(designWidth, designHeight, output);
        float scale = MathF.Min(output.Width / (float)designWidth, output.Height / (float)designHeight);
        Vector2 size = new Vector2(designWidth, designHeight) * scale;
        Vector2 origin = Center(output, size);
        return new ViewportLayout(output, new Vector2(scale), origin, PixelBounds.Clip(output, origin, origin + size));
    }

    public static ViewportLayout IntegerFit(int designWidth, int designHeight, int width, int height)
        => IntegerFit(designWidth, designHeight, new Rectangle(0, 0, width, height));

    /// <summary>Uses integer magnification and pixel-aligned placement, falling back to Fit for downscaling.</summary>
    public static ViewportLayout IntegerFit(int designWidth, int designHeight, Rectangle output)
    {
        if (output.Width < designWidth || output.Height < designHeight)
        {
            return Fit(designWidth, designHeight, output);
        }

        Validate(designWidth, designHeight, output);
        int scale = Math.Min(output.Width / designWidth, output.Height / designHeight);
        int width = designWidth * scale;
        int height = designHeight * scale;
        int x = output.X + (output.Width - width) / 2;
        int y = output.Y + (output.Height - height) / 2;
        return new ViewportLayout(output, new Vector2(scale), new Vector2(x, y), new Rectangle(x, y, width, height));
    }

    public static ViewportLayout Cover(int designWidth, int designHeight, int width, int height)
        => Cover(designWidth, designHeight, new Rectangle(0, 0, width, height));

    /// <summary>Fills the output at a uniform scale and crops the excess on opposite sides.</summary>
    public static ViewportLayout Cover(int designWidth, int designHeight, Rectangle output)
    {
        Validate(designWidth, designHeight, output);
        float scale = MathF.Max(output.Width / (float)designWidth, output.Height / (float)designHeight);
        Vector2 origin = Center(output, new Vector2(designWidth, designHeight) * scale);
        return new ViewportLayout(output, new Vector2(scale), origin, output);
    }

    public static ViewportLayout Stretch(int designWidth, int designHeight, int width, int height)
        => Stretch(designWidth, designHeight, new Rectangle(0, 0, width, height));

    /// <summary>Scales each axis independently to fill the output without cropping.</summary>
    public static ViewportLayout Stretch(int designWidth, int designHeight, Rectangle output)
    {
        Validate(designWidth, designHeight, output);
        Vector2 scale = new(output.Width / (float)designWidth, output.Height / (float)designHeight);
        return new ViewportLayout(output, scale, new Vector2(output.X, output.Y), output);
    }

    public Vector2 ToTarget(Vector2 logical)
    {
        RequireInitialized();
        return Vector2.Transform(logical, Transform);
    }

    /// <summary>Converts a target point without clamping it to the visible region.</summary>
    public Vector2 ToLogical(Vector2 target)
    {
        RequireInitialized();
        return (target - Transform.Translation) / new Vector2(Transform.M11, Transform.M22);
    }

    private void RequireInitialized()
    {
        if (OutputBounds.Width == 0)
        {
            throw new InvalidOperationException(SR.LayoutNotInitialized);
        }
    }

    /// <summary>Converts a target point only if it is inside the drawable pixel region.</summary>
    public bool TryToLogical(Vector2 target, out Vector2 logical)
    {
        if (target.X >= ClipBounds.Left && target.X < ClipBounds.Right &&
            target.Y >= ClipBounds.Top && target.Y < ClipBounds.Bottom)
        {
            logical = ToLogical(target);
            return true;
        }

        logical = default;
        return false;
    }

    private static Vector2 Center(Rectangle output, Vector2 size)
        => new(output.X + (output.Width - size.X) * 0.5f, output.Y + (output.Height - size.Y) * 0.5f);

    private static void Validate(int designWidth, int designHeight, Rectangle output)
    {
        if (designWidth <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(designWidth), SR.DesignSizeInvalid);
        }
        if (designHeight <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(designHeight), SR.DesignSizeInvalid);
        }
        if (!PixelBounds.FitsInside(output, int.MaxValue, int.MaxValue))
        {
            throw new ArgumentOutOfRangeException(nameof(output), SR.ViewportInvalid);
        }
    }
}
