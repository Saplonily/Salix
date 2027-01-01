using System.Drawing;
using System.Numerics;
using Salix.Actions;
using Salix.Rendering;
using static Salix.Sample.Pointers.LabArt;

namespace Salix.Sample.Pointers;

internal sealed class InkPage : LabPage
{
    private const float PaperTop = 64;
    private const int SegmentLimit = 8192;
    private static readonly string[] Tools = ["Samples", "Frames", "Both", "Eraser"];
    private readonly Queue<(Vector2 From, Vector2 To, Vector4 Color, float Width, bool Frame, bool Erase)> _lines = new();
    private readonly PointerTracker<PointerId> _strokes = new();
    private int _mode = 2;
    private bool _eraser;
    private int _samples;
    private int _frames;
    private float? _pressure;

    private static RectangleF Paper(Vector2 size) => new(16, PaperTop, size.X - 32, size.Y - PaperTop - 56);

    private static RectangleF Tool(Vector2 size, int index)
    {
        float w = (size.X - 36) / 4;
        return new RectangleF(18 + w * index, 10, w - 4, 42);
    }

    public override void Update(InputContext input, Vector2 size, float dt)
    {
        foreach (var contact in input.PointerContacts.Ended)
        {
            for (int i = 0; i < Tools.Length; i++)
            {
                if (!Clicked(contact, Tool(size, i))) continue;
                if (i == 3) _eraser = !_eraser;
                else _mode = i;
            }
        }

        var paper = Paper(size);
        foreach (var change in _strokes.Process(input))
        {
            if (change.TryGetPress(out var press))
            {
                if (paper.Contains(press.Position.X, press.Position.Y) && press.TryCapture(press.Pointer))
                    AddSample(press.ContactId, press.Sample, press.Button);
            }
            else if (change.TryGetTracked(out var pointer) && !pointer.Canceled)
            {
                if (pointer.Delta != Vector2.Zero) AddSample(pointer.ContactId, pointer.Sample, pointer.Button);
                if (pointer.TryGetEnded(out var ended)) AddFrame(ended);
            }
        }
        foreach (var (_, contact) in _strokes.Active) AddFrame(contact);

        void AddSample(PointerContactId id, PointerEvent sample, MouseButton? button)
        {
            Add(id, sample.Position, sample.Delta, sample.Pressure, Erase(sample.Tool, button), frame: false);
            _samples++;
            _pressure = sample.Pressure;
        }

        void AddFrame(PointerContact contact)
        {
            if (!contact.Started && contact.Delta == Vector2.Zero) return;
            Add(contact.Id, contact.Position, contact.Delta, contact.Pressure, Erase(contact.Tool, contact.Button), frame: true);
            _frames++;
        }

        bool Erase(TouchTool? tool, MouseButton? button) => _eraser || tool == TouchTool.Eraser || button == MouseButton.Right;

        void Add(PointerContactId id, Vector2 end, Vector2 delta, float? pressure, bool erase, bool frame)
        {
            float width = erase ? 36 : 3 + 12 * Math.Clamp(pressure ?? 0.45f, 0, 1);
            if (_lines.Count == SegmentLimit) _lines.Dequeue();
            _lines.Enqueue((end - delta, end, Color(id), width, frame, erase));
        }
    }

    public override void Draw(Canvas2D canvas, Vector2 size, LabArt art)
    {
        for (int i = 0; i < Tools.Length; i++)
        {
            var bounds = Tool(size, i);
            bool selected = i == 3 ? _eraser : _mode == i;
            Vector4 color = i == 3 ? Coral : Palette[3];
            canvas.Rectangle(bounds, selected ? color with { W = 0.22f } : Panel);
            art.Label(canvas, Tools[i], bounds.X + bounds.Width / 2, 20, 21, selected ? color : Muted, bounds.Width - 8, true);
        }
        RectangleF paper = Paper(size);
        canvas.Rectangle(paper, Panel);
        Canvas2D pad = canvas.Clipped(paper);
        if (_lines.Count == 0)
        {
            art.Label(pad, "Draw a fast curve", size.X / 2, size.Y / 2 - 40, 34, Vector4.One, centered: true);
            art.Label(pad, "Color: samples     White: once per frame", size.X / 2, size.Y / 2 + 5, 21, Muted, size.X - 64, true);
        }
        foreach (var line in _lines)
        {
            if ((_mode == 0 && line.Frame) || (_mode == 1 && !line.Frame)) continue;
            bool overlay = line.Frame && _mode == 2 && !line.Erase;
            float width = overlay ? 1.5f : line.Width;
            Vector4 color = line.Erase ? Panel : overlay ? Vector4.One : line.Color;
            if (line.To == line.From)
                Ring(pad.Translated(line.To), width / 2, width / 2, color);
            else
            {
                Vector2 cap = Vector2.Normalize(line.To - line.From) * (width * 0.25f);
                pad.Line(line.From - cap, line.To + cap, color, width);
            }
            if (overlay) pad.Rectangle(line.To - new Vector2(2), new(4), color);
        }
        string pressure = _pressure?.ToString("F2") ?? "--";
        art.Hint(canvas, size, $"Samples   {_samples}       Frame points   {_frames}       Pressure   {pressure}");
    }
}
