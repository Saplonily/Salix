using System.Numerics;
using Salix.Rendering;

namespace Salix.Sample.Pointers;

internal sealed class LabArt
{
    public static readonly Vector4 Panel = new(0.012f, 0.021f, 0.043f, 1);
    public static readonly Vector4 Rule = new(0.044f, 0.077f, 0.125f, 1);
    public static readonly Vector4 Muted = new(0.35f, 0.48f, 0.63f, 1);
    public static readonly Vector4 Coral = new(1, 0.19f, 0.16f, 1);
    public static readonly Vector4[] Palette =
    [
        new(0.05f, 0.95f, 0.68f, 1), new(0.63f, 0.36f, 1, 1), new(1, 0.57f, 0.09f, 1),
        new(0.09f, 0.56f, 1, 1), new(1, 0.23f, 0.55f, 1), new(0.55f, 0.94f, 0.15f, 1),
        new(0.32f, 0.27f, 1, 1), new(1, 0.33f, 0.08f, 1), new(0.17f, 0.9f, 1, 1), new(1, 0.88f, 0.25f, 1)
    ];

    private readonly BitmapFont _font;

    public LabArt(BitmapFont font) => _font = font;

    public void Label(Canvas2D canvas, string text, float x, float y, float height, Vector4 color,
        float maxWidth = float.PositiveInfinity, bool centered = false)
    {
        float scale = height / _font.LineHeight;
        if (centered || float.IsFinite(maxWidth))
        {
            float width = _font.Measure(text).X;
            scale = Math.Min(scale, maxWidth / width);
            if (centered) x -= width * scale / 2;
        }
        canvas.Text(_font, text, new(x, y + (height - scale * _font.LineHeight) / 2), color, scale);
    }

    public void Hint(Canvas2D canvas, Vector2 size, string text)
        => Label(canvas, text, size.X / 2, size.Y - 32, 21, Muted, size.X - 36, true);

    public static Vector4 Color(PointerContact contact) => Color(contact.Id);
    public static Vector4 Color(PointerContactId id) => Palette[id.Value % Palette.Length];

    public static void Grid(Canvas2D canvas, Vector2 size)
    {
        for (float y = 20; y < size.Y - 12; y += 32)
            for (float x = 24; x < size.X - 16; x += 32)
                canvas.Rectangle(new(x, y), new(2), Rule);
    }

    public static void Marker(Canvas2D canvas, float radius, Vector4 color)
    {
        Ring(canvas, radius + 5, 10, color with { W = 0.12f });
        Ring(canvas, radius, 2.5f, color);
        Ring(canvas, 6, 6, color);
    }

    public static void Ring(Canvas2D canvas, float radius, float thickness, Vector4 color, float progress = 1)
    {
        int steps = (int)MathF.Ceiling(48 * progress);
        Vector2 previous = -Vector2.UnitY;
        for (int i = 1; i <= steps; i++)
        {
            var (x, y) = MathF.SinCos(i * MathF.Tau * progress / steps);
            Vector2 next = new(x, -y);
            canvas.Quad(previous * radius, next * radius, next * (radius - thickness), previous * (radius - thickness), color);
            previous = next;
        }
    }
}
