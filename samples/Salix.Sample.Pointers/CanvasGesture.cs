using System.Numerics;
using Salix.Actions;
using Salix.Rendering;
using static Salix.Sample.Pointers.LabArt;

namespace Salix.Sample.Pointers;

internal interface IGrabTarget
{
    string Name { get; }
    void Grab(Vector2 point);
    void Move(Vector2 point);
    void End(bool canceled);

    static void Continue(PointerChange<IGrabTarget> change)
    {
        if (change.TryGetLost(out var lost)) lost.Slot.End(canceled: true);
        else if (change.TryGetTracked(out var pointer))
        {
            if (!pointer.Canceled) pointer.Slot.Move(pointer.Position);
            if (!pointer.Moved) pointer.Slot.End(pointer.Canceled);
        }
    }
}

internal sealed class CanvasGesture
{
    private readonly Grip _first;
    private readonly Grip _second;
    private readonly Vector2 _size;
    public Vector2 Center { get; private set; }
    public float Angle { get; private set; }
    public float Scale { get; private set; } = 1;
    public Matrix3x2 Transform => Matrix3x2.CreateScale(Scale) * Matrix3x2.CreateRotation(Angle) * Matrix3x2.CreateTranslation(Center);

    public CanvasGesture(Vector2 size)
    {
        _size = size;
        Center = size / 2;
        _first = new Grip(this, "Grip A");
        _second = new Grip(this, "Grip B");
    }

    public Vector2 ToWorld(Vector2 point) => Vector2.Transform(point - Center, Matrix3x2.CreateRotation(-Angle)) / Scale;

    public void Capture(PointerPress<IGrabTarget> press)
    {
        if (press.TryCapture(_first)) _first.Grab(press.Position);
        else if (press.TryCapture(_second)) _second.Grab(press.Position);
    }

    public void Update(InputContext input, float dt)
    {
        if (input.MouseWheelDelta.Y != 0 && input.MousePosition.Y >= 0)
            TransformAround(input.MousePosition, MathF.Pow(1.12f, input.MouseWheelDelta.Y), 0);
        int turn = (input.IsKeyDown(KeyCode.E) ? 1 : 0) - (input.IsKeyDown(KeyCode.Q) ? 1 : 0);
        Angle = MathF.IEEERemainder(Angle + turn * dt * 1.8f, MathF.Tau);
        Vector2 margin = new(28, 64);
        Center = Vector2.Clamp(Center, margin, _size - margin);
    }

    private void TransformAround(Vector2 pivot, float ratio, float angle)
    {
        float next = Math.Clamp(Scale * ratio, 0.35f, 3);
        Center = pivot + Vector2.Transform(Center - pivot, Matrix3x2.CreateRotation(angle)) * (next / Scale);
        Scale = next;
        Angle += angle;
    }

    public void DrawGrips(Canvas2D stage)
    {
        if (_first.Point is Vector2 a && _second.Point is Vector2 b)
        {
            stage.Line(a, b, Vector4.One, 2);
            Marker(stage.Translated((a + b) / 2), 10, Palette[0]);
        }
        if (_first.Point is Vector2 first) Marker(stage.Translated(first), 22, Palette[1]);
        if (_second.Point is Vector2 second) Marker(stage.Translated(second), 22, Palette[1]);
    }

    private sealed class Grip : IGrabTarget
    {
        private readonly CanvasGesture _canvas;
        public string Name { get; }
        public Vector2? Point { get; private set; }

        public Grip(CanvasGesture canvas, string name)
        {
            _canvas = canvas;
            Name = name;
        }

        public void Grab(Vector2 point) => Point = point;
        public void End(bool canceled) => Point = null;

        public void Move(Vector2 point)
        {
            Vector2 before = Point!.Value;
            Point = point;
            Grip other = this == _canvas._first ? _canvas._second : _canvas._first;
            if (other.Point is not Vector2 pivot)
            {
                _canvas.Center += point - before;
                return;
            }
            Vector2 a = before - pivot;
            Vector2 b = point - pivot;
            if (a.LengthSquared() > 16 && b.LengthSquared() > 16)
            {
                float angle = MathF.Atan2(Vector2.Cross(a, b), Vector2.Dot(a, b));
                _canvas.TransformAround(pivot, b.Length() / a.Length(), angle);
            }
        }
    }
}
