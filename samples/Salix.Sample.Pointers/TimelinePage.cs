using System.Drawing;
using System.Numerics;
using Salix.Rendering;
using static Salix.Sample.Pointers.LabArt;

namespace Salix.Sample.Pointers;

internal sealed class TimelinePage : LabPage
{
    private const double SpanSeconds = 3;
    private const float Left = 96;
    private readonly List<PointerContact> _rows = [];
    private readonly Queue<(double Time, int Events)> _frames = new();
    private readonly Queue<(double Time, int Events)> _steps = new();
    private double _now;
    private bool _frozen;

    private static RectangleF FreezeButton(Vector2 size) => new(size.X - 120, 9, 100, 43);

    public void RecordFixed(InputContext input)
    {
        if (!_frozen) _steps.Enqueue((input.TimestampSeconds, input.PointerEvents.Count));
    }

    public override void Update(InputContext input, Vector2 size, float dt)
    {
        foreach (var contact in input.PointerContacts.Ended)
        {
            if (!Clicked(contact, FreezeButton(size))) continue;
            _frozen = !_frozen;
            if (!_frozen)
            {
                _frames.Clear();
                _steps.Clear();
                _rows.Clear();
            }
            break;
        }
        if (_frozen) return;
        _now = input.TimestampSeconds;
        _frames.Enqueue((_now, input.PointerEvents.Count));
        while (_frames.TryPeek(out var frame) && frame.Time < _now - SpanSeconds) _frames.Dequeue();
        while (_steps.TryPeek(out var step) && step.Time < _now - SpanSeconds) _steps.Dequeue();

        for (int i = _rows.Count - 1; i >= 0; i--)
        {
            var row = _rows[i];
            if (row.Active && input.PointerContacts.TryGet(row.Id, out var current)) _rows[i] = current;
            else if (row.Active || row.TimestampSeconds < _now - SpanSeconds) _rows.RemoveAt(i);
        }
        foreach (var contact in input.PointerContacts.Started)
        {
            if (contact.StartPosition.Y >= 0 &&
                !FreezeButton(size).Contains(contact.StartPosition.X, contact.StartPosition.Y)) _rows.Add(contact);
        }
    }

    public override void Draw(Canvas2D canvas, Vector2 size, LabArt art)
    {
        float right = size.X - 22;
        float bottom = size.Y - 52;
        float X(double t) => right - (float)Math.Clamp((_now - t) / SpanSeconds, 0, 1) * (right - Left);
        art.Label(canvas, "Input clock   /   last 3 seconds", 20, 17, 23, Vector4.One, size.X - 160);
        canvas.Rectangle(FreezeButton(size), _frozen ? Palette[5] : Rule);
        art.Label(canvas, _frozen ? "Resume" : "Freeze", size.X - 70, 20, 20, _frozen ? Panel : Vector4.One, centered: true);
        for (int i = 0; i <= 6; i++)
        {
            float x = X(_now - i * 0.5);
            canvas.Line(new(x, 89), new(x, bottom), Rule);
            art.Label(canvas, i == 0 ? "now" : $"-{i * 0.5:F1}s", x, 63, 16, Muted, 42, true);
        }
        DrawWindows(_frames, "Frame", 109, Palette[0]);
        DrawWindows(_steps, $"Fixed {PointerLab.FixedRate} Hz", 155, Palette[3]);
        canvas.Line(new(20, 184), new(right, 184), Rule);
        if (_rows.Count == 0)
            art.Label(canvas, "Press and hold to add a track", size.X / 2, (bottom + 154) / 2, 24, Muted, size.X - 36, true);

        float y = 211;
        int first = Math.Max(0, _rows.Count - (int)((bottom - 190) / 36));
        for (int i = first; i < _rows.Count; i++, y += 36)
        {
            PointerContact row = _rows[i];
            Vector4 color = row.Canceled ? Coral : Color(row);
            art.Label(canvas, $"#{row.Id.Value}", 20, y - 11, 21, color, Left - 26);
            float start = X(row.StartTimestampSeconds);
            float end = Math.Max(start, X(row.TimestampSeconds));
            canvas.Line(new(start, y), new(end, y), color with { W = 0.7f }, 7);
            if (row.StartTimestampSeconds >= _now - SpanSeconds)
                canvas.Line(new(start, y - 9), new(start, y + 9), color, 3);
            if (row.Canceled)
            {
                canvas.Line(new(end - 6, y - 6), new(end + 6, y + 6), color, 3);
                canvas.Line(new(end - 6, y + 6), new(end + 6, y - 6), color, 3);
            }
            else Ring(canvas.Translated(end, y), 7, row.Active ? 7 : 2, color);
        }
        art.Hint(canvas, size, "Ticks: updates    /    Tall ticks: samples    /    X: cancel");

        void DrawWindows(Queue<(double Time, int Events)> windows, string name, float cy, Vector4 color)
        {
            art.Label(canvas, name, 20, cy - 11, 20, color, Left - 27);
            foreach (var window in windows)
            {
                float x = X(window.Time);
                float h = window.Events == 0 ? 4 : Math.Min(18, 8 + window.Events);
                canvas.Line(new(x, cy - h), new(x, cy + h), window.Events == 0 ? Rule : color, 2);
            }
        }
    }
}
