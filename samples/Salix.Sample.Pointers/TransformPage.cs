using System.Numerics;
using Salix.Actions;
using Salix.Rendering;
using static Salix.Sample.Pointers.LabArt;

namespace Salix.Sample.Pointers;

internal sealed class TransformPage : LabPage
{
    private readonly PointerTracker<IGrabTarget> _grips = new(ReferenceEqualityComparer.Instance);
    private readonly CanvasGesture _canvas;

    public TransformPage(Vector2 size)
    {
        _canvas = new CanvasGesture(size);
    }

    public override void Update(InputContext input, Vector2 size, float dt)
    {
        foreach (var change in _grips.Process(input))
        {
            if (change.TryGetPress(out var press))
            {
                if (press.Position.Y >= 0 && press.Button is null or MouseButton.Left) _canvas.Capture(press);
            }
            else IGrabTarget.Continue(change);
        }
        _canvas.Update(input, dt);
    }

    public override void Draw(Canvas2D canvas, Vector2 size, LabArt art)
    {
        Grid(canvas, size);
        Vector2 center = _canvas.Center;
        Canvas2D stage = canvas.Clipped(new(0, 48, size.X, size.Y - 94));
        DrawCard(stage.Transformed(_canvas.Transform), art);
        _canvas.DrawGrips(stage);
        string status = $"{_canvas.Scale:F2}x     /     {_canvas.Angle * 180 / MathF.PI:F0} deg     /     Center  {center.X:F0}, {center.Y:F0}";
        art.Label(canvas, status, size.X / 2, 12, 23, Palette[1], size.X - 40, true);
        art.Hint(canvas, size, "Drag to move   /   Pinch and twist   /   Wheel + Q E");
    }

    private static void DrawCard(Canvas2D card, LabArt art)
    {
        card.Rectangle(new(-144, -91), new(304, 204), new Vector4(0, 0, 0, 0.45f));
        card.Rectangle(new(-152, -102), new(304, 204), Vector4.One);
        card.Rectangle(new(-144, -94), new(288, 150), new Vector4(0.13f, 0.09f, 0.37f, 1));
        Ring(card.Translated(65, -38), 37, 37, Palette[2]);
        for (int i = 0; i < 24; i++)
            card.Rectangle(new(-137 + i * 11, -88 + i * 37 % 39), new(2), Vector4.One);
        card.Triangle(new(-144, 56), new(-45, -65), new(98, 56), Palette[1]);
        card.Triangle(new(-45, -65), new(-12, 56), new(98, 56), new(0.28f, 0.16f, 0.68f, 1));
        card.Triangle(new(-52, 56), new(62, -16), new(144, 56), Palette[3]);
        card.Triangle(new(-144, -9), new(-144, 56), new(52, 56), Palette[0]);
        card.Triangle(new(-12, 56), new(144, 56), new(144, 8), Panel);
        art.Label(card, "ALPINE   /   01", -140, 65, 23, Panel);
        for (int i = 0; i < 3; i++) card.Rectangle(new(84 + 20 * i, 68), new(15), Palette[i]);
    }
}
