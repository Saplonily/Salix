using System.Numerics;
using Salix.Actions;
using Salix.Rendering;
using static Salix.Sample.Pointers.LabArt;

namespace Salix.Sample.Pointers;

internal sealed class PointerView : LabPage
{
    private const double TrailSeconds = 1.25;
    private const double EchoSeconds = 0.65;
    private readonly PointerTracker<PointerContactId> _trails = new();
    private readonly List<PointerContact> _active = [];
    private double _time;
    private readonly Queue<(Vector2 From, Vector2 To, Color Color, double Time)> _trail = new();
    private readonly Queue<(PointerContact Contact, double Time)> _echoes = new();
    private PointerContact? _lastEnded;

    public override void Update(InputContext input, Vector2 size, float dt)
    {
        double now = _time += dt;
        while (_trail.TryPeek(out var segment) && now - segment.Time >= TrailSeconds) _trail.Dequeue();
        while (_echoes.TryPeek(out var echo) && now - echo.Time >= EchoSeconds) _echoes.Dequeue();

        int lastSegment = -1;
        foreach (var change in _trails.Process(input))
        {
            if (change.TryGetPress(out var press) && press.Position.Y >= 0) press.TryCapture(press.ContactId);
            if (!change.TryGetTracked(out var pointer)) continue;
            if (pointer.TryGetEnded(out var ended))
            {
                _echoes.Enqueue((ended, now));
                _lastEnded = ended;
            }
            // A shared mouse move draws one segment in the oldest held button's color.
            if (pointer.Delta == Vector2.Zero || lastSegment == pointer.Sample.EventIndex) continue;
            lastSegment = pointer.Sample.EventIndex;
            _trail.Enqueue((pointer.Position - pointer.Delta, pointer.Position, LabArt.ColorFor(pointer.ContactId), now));
        }
        _active.Clear();
        foreach (var (_, contact) in _trails.Active) _active.Add(contact);
    }

    public override void Draw(Canvas2D canvas, Vector2 size, LabArt art)
    {
        double now = _time;
        int rows = Math.Max(1, _active.Count + (_lastEnded.HasValue ? 1 : 0));
        float tableY = size.Y - 56 - rows * 34;
        Grid(canvas, new Vector2(size.X, tableY));
        DrawTable(canvas.Translated(0, tableY), size.X, art);
        if (_active.Count == 0 && _trail.Count == 0 && _echoes.Count == 0)
            DrawHint(canvas.Translated(size.X / 2, tableY / 2), now, art);

        foreach (var (from, to, color, time) in _trail)
        {
            float fade = 1 - (float)((now - time) / TrailSeconds);
            canvas.Line(from, to, color with { A = fade * 0.13f }, 10 * fade);
            canvas.Line(from, to, color with { A = fade }, 4 * fade);
        }
        foreach (var (contact, time) in _echoes)
        {
            float t = (float)((now - time) / EchoSeconds);
            Canvas2D pulse = canvas.Translated(contact.Position).WithOpacity(1 - t);
            if (contact.Canceled)
            {
                float r = 10 + 14 * t;
                pulse.Line(new(-r, -r), new(r, r), Coral, 4);
                pulse.Line(new(-r, r), new(r, -r), Coral, 4);
            }
            else pulse.Ring(Vector2.Zero, 20 + 48 * t, 3, Color(contact));
        }
        foreach (PointerContact contact in _active)
        {
            Color color = Color(contact);
            Vector2 start = contact.StartPosition;
            canvas.Line(start, contact.Position, color with { A = 0.4f }, 1.5f);
            canvas.Line(start - new Vector2(7, 0), start + new Vector2(7, 0), color, 2);
            canvas.Line(start - new Vector2(0, 7), start + new Vector2(0, 7), color, 2);
            float radius = contact.Button is MouseButton button
                ? 22 + (int)button * 7
                : 25 + 12 * Math.Clamp(contact.Pressure ?? 0, 0, 1);
            Marker(canvas.Translated(contact.Position), radius, color);
        }
    }

    private void DrawTable(Canvas2D canvas, float width, LabArt art)
    {
        canvas.Line(new(24, 0), new(width - 24, 0), Rule);
        float w = width - 64;
        art.Label(canvas, "CONTACT", 32, 10, 16, Muted);
        art.Label(canvas, "STATE", 32 + w * 0.28f, 10, 16, Muted);
        art.Label(canvas, "TIME", 32 + w * 0.45f, 10, 16, Muted);
        art.Label(canvas, "DX / DY", 32 + w * 0.62f, 10, 16, Muted);
        art.Label(canvas, "PRESSURE", 32 + w * 0.86f, 10, 16, Muted, w * 0.14f);
        float y = 42;
        foreach (PointerContact contact in _active)
        {
            canvas.Rectangle(new(20, y - 6), new(width - 40, 32), Panel);
            canvas.Rectangle(new(20, y - 6), new(3, 32), Color(contact));
            Row(contact);
            y += 34;
        }
        if (_lastEnded is PointerContact last) Row(last);
        else if (_active.Count == 0) art.Label(canvas, "Waiting for input", 32, y, 20, Muted);

        void Row(PointerContact contact)
        {
            string source = contact.Button?.ToString() ?? $"{contact.Tool} {contact.Pointer.Id}";
            string state = contact.Active ? "HELD" : contact.Canceled ? "CANCEL" : "UP";
            Color color = contact.Active ? Color.White : Muted;
            art.Label(canvas, $"#{contact.Id.Value}  {source}", 32, y, 20, Color(contact), w * 0.26f);
            art.Label(canvas, state, 32 + w * 0.28f, y, 20, contact.Canceled ? Coral : color, w * 0.15f);
            art.Label(canvas, $"{contact.DurationSeconds:F2}s", 32 + w * 0.45f, y, 20, color, w * 0.15f);
            art.Label(canvas, $"{contact.Displacement.X:F0} / {contact.Displacement.Y:F0}", 32 + w * 0.62f, y, 20, color, w * 0.22f);
            art.Label(canvas, contact.Pressure?.ToString("F2") ?? "--", 32 + w * 0.86f, y, 20, color, w * 0.14f);
        }
    }

    private static void DrawHint(Canvas2D canvas, double now, LabArt art)
    {
        for (int i = 0; i < 2; i++)
        {
            float height = (i == 0 ? 1 : -1) * (24 + 4 * MathF.Sin((float)now * 2));
            Vector2 point = new(-100, -40 - height);
            for (int step = 1; step <= 48; step++)
            {
                float t = step / 48f;
                Vector2 next = new(-100 + 190 * t, -40 - height * MathF.Cos(t * MathF.PI));
                canvas.Line(point, next, Palette[i] with { A = t }, 4 * t);
                point = next;
            }
            Marker(canvas.Translated(point), 17, Palette[i]);
        }
        art.Label(canvas, "Drag anywhere", 0, 22, 36, Color.White, centered: true);
        art.Label(canvas, "Try multiple fingers or mouse buttons", 0, 66, 21, Muted, centered: true);
    }
}
