using System.Drawing;
using System.Numerics;

namespace Salix.Rendering;

public readonly partial struct Canvas2D
{
    /// <summary>Fills a circle with its center and radius in local coordinates.</summary>
    public void Circle(Vector2 center, float radius, Vector4 color, CanvasMaterial? material = null)
        => Circle(center, radius, 48, color, material);

    /// <summary>Fills a circle using the requested number of segments around its circumference.</summary>
    public void Circle(Vector2 center, float radius, int resolution, Vector4 color, CanvasMaterial? material = null)
    {
        RequireActive();
        ValidateRadius(radius);
        ValidateResolution(resolution);
        if (IsClipEmpty || radius == 0) return;

        Vector2 previous = center + new Vector2(0, -radius);
        for (int i = 1; i <= resolution; i++)
        {
            float angle = i * MathF.Tau / resolution;
            var (sin, cos) = MathF.SinCos(angle);
            Vector2 next = center + new Vector2(sin, -cos) * radius;
            WriteSolidQuad(center, previous, next, next, color, material);
            previous = next;
        }
    }

    /// <summary>Draws a circular stroke centered at the given point. Progress sweeps clockwise from the top.</summary>
    public void Ring(Vector2 center, float radius, float thickness, Vector4 color, float progress = 1,
        CanvasMaterial? material = null)
        => Ring(center, new Vector2(radius), thickness, color, progress, material);

    /// <summary>Draws a circular stroke using the requested number of segments around a full circumference.</summary>
    public void Ring(Vector2 center, float radius, float thickness, int resolution, Vector4 color, float progress = 1,
        CanvasMaterial? material = null)
        => Ring(center, new Vector2(radius), thickness, resolution, color, progress, material);

    /// <summary>Draws an elliptical stroke centered at the given point. Progress sweeps clockwise from the top.</summary>
    public void Ring(Vector2 center, Vector2 radii, float thickness, Vector4 color, float progress = 1,
        CanvasMaterial? material = null)
        => Ring(center, radii, thickness, 48, color, progress, material);

    /// <summary>Draws an elliptical stroke using the requested number of segments around a full circumference.</summary>
    public void Ring(Vector2 center, Vector2 radii, float thickness, int resolution, Vector4 color, float progress = 1,
        CanvasMaterial? material = null)
    {
        RequireActive();
        ValidateRadius(radii.X);
        ValidateRadius(radii.Y);
        ValidateThickness(thickness);
        ValidateResolution(resolution);
        if (!float.IsFinite(progress) || progress < 0 || progress > 1)
        {
            throw new ArgumentOutOfRangeException(nameof(progress), SR.ProgressInvalid);
        }
        if (IsClipEmpty || radii.X == 0 || radii.Y == 0 || thickness == 0 || progress == 0) return;

        int segments = Math.Max(1, (int)Math.Ceiling((double)resolution * progress));
        bool filled = thickness >= MathF.Min(radii.X, radii.Y);
        Vector2 previousOuter = center + new Vector2(0, -radii.Y);
        Vector2 previousInner = filled ? center : previousOuter + new Vector2(0, thickness);
        for (int i = 1; i <= segments; i++)
        {
            float angle = i * MathF.Tau * progress / segments;
            var (sin, cos) = MathF.SinCos(angle);
            Vector2 direction = new(sin, -cos);
            Vector2 nextOuter = center + new Vector2(direction.X * radii.X, direction.Y * radii.Y);
            Vector2 normal = Vector2.Normalize(new Vector2(direction.X * radii.Y, direction.Y * radii.X));
            Vector2 nextInner = filled ? center : nextOuter - normal * thickness;
            WriteSolidQuad(previousOuter, nextOuter, nextInner, previousInner, color, material);
            previousOuter = nextOuter;
            previousInner = nextInner;
        }
    }

    /// <summary>Draws a flat-ended line centered on the segment, with thickness in local units.</summary>
    public void Line(Vector2 from, Vector2 to, Vector4 color, float thickness = 1, CanvasMaterial? material = null)
    {
        RequireActive();
        ValidateThickness(thickness);
        if (IsClipEmpty || thickness == 0 || from == to) return;

        Vector2 delta = to - from;
        Vector2 normal = Vector2.Normalize(new Vector2(-delta.Y, delta.X)) * (thickness * 0.5f);
        WriteSolidQuad(from - normal, to - normal, to + normal, from + normal, color, material);
    }

    public void Rectangle(RectangleF rectangle, Vector4 color, CanvasMaterial? material = null)
        => Rectangle(new Vector2(rectangle.X, rectangle.Y), new Vector2(rectangle.Width, rectangle.Height), color, material);

    public void Rectangle(Vector2 position, Vector2 size, Vector4 color, CanvasMaterial? material = null)
    {
        RequireActive();
        if (IsClipEmpty || size.X == 0 || size.Y == 0) return;

        Vector2 end = position + size;
        WriteSolidQuad(position, new Vector2(end.X, position.Y), end, new Vector2(position.X, end.Y), color, material);
    }

    /// <summary>Strokes inside the rectangle, filling it when the inner opening disappears.</summary>
    public void RectangleOutline(RectangleF rectangle, Vector4 color, float thickness = 1, CanvasMaterial? material = null)
    {
        RequireActive();
        ValidateThickness(thickness);
        if (IsClipEmpty || thickness == 0 || rectangle.Width == 0 || rectangle.Height == 0) return;

        Vector2 a = new(rectangle.Left, rectangle.Top);
        Vector2 b = new(rectangle.Right, rectangle.Top);
        Vector2 c = new(rectangle.Right, rectangle.Bottom);
        Vector2 d = new(rectangle.Left, rectangle.Bottom);
        if (2 * thickness >= MathF.Min(MathF.Abs(rectangle.Width), MathF.Abs(rectangle.Height)))
        {
            WriteSolidQuad(a, b, c, d, color, material);
            return;
        }

        // Share corner diagonals so translucent edges cover each pixel only once, even under shear.
        Vector2 inset = new(MathF.CopySign(thickness, rectangle.Width), MathF.CopySign(thickness, rectangle.Height));
        Vector2 innerA = a + inset;
        Vector2 innerC = c - inset;
        Vector2 innerB = new(innerC.X, innerA.Y);
        Vector2 innerD = new(innerA.X, innerC.Y);
        WriteSolidQuad(a, b, innerB, innerA, color, material);
        WriteSolidQuad(b, c, innerC, innerB, color, material);
        WriteSolidQuad(c, d, innerD, innerC, color, material);
        WriteSolidQuad(d, a, innerA, innerD, color, material);
    }

    /// <summary>Fills a convex quadrilateral given its boundary vertices in either winding order.</summary>
    public void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Vector4 color, CanvasMaterial? material = null)
    {
        RequireActive();
        Vector2 ab = b - a;
        Vector2 bc = c - b;
        Vector2 cd = d - c;
        Vector2 da = a - d;
        float turnA = Vector2.Cross(da, ab);
        float turnB = Vector2.Cross(ab, bc);
        float turnC = Vector2.Cross(bc, cd);
        float turnD = Vector2.Cross(cd, da);
        float min = MathF.Min(MathF.Min(turnA, turnB), MathF.Min(turnC, turnD));
        float max = MathF.Max(MathF.Max(turnA, turnB), MathF.Max(turnC, turnD));
        if (min < 0 && max > 0) throw new ArgumentException(SR.QuadNotConvex);
        if (IsClipEmpty || (min == 0 && max == 0)) return;

        WriteSolidQuad(a, b, c, d, color, material);
    }

    public void Triangle(Vector2 a, Vector2 b, Vector2 c, Vector4 color, CanvasMaterial? material = null)
    {
        RequireActive();
        if (IsClipEmpty || Vector2.Cross(b - a, c - a) == 0) return;

        WriteSolidQuad(a, b, c, c, color, material);
    }

    private static void ValidateThickness(float thickness)
    {
        if (!float.IsFinite(thickness) || thickness < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(thickness), SR.ThicknessInvalid);
        }
    }

    private static void ValidateRadius(float radius)
    {
        if (!float.IsFinite(radius) || radius < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(radius), SR.RadiusInvalid);
        }
    }

    private static void ValidateResolution(int resolution)
    {
        if (resolution < 3)
        {
            throw new ArgumentOutOfRangeException(nameof(resolution), SR.ResolutionInvalid);
        }
    }

    private void WriteSolidQuad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Vector4 color, CanvasMaterial? material)
    {
        Span<VertexPositionTextureColor> vertices = ReserveQuad(_pass.WhiteTexture, material);
        Vector2 uv = new(0.5f);
        QuadGeometry.Write(vertices, a, b, c, d, Premultiply(color), uv, uv, Transform, TargetSize);
    }
}
