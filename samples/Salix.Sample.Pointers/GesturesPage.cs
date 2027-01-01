using System.Numerics;
using Salix.Actions;
using Salix.Gameplay;
using Salix.Rendering;
using static Salix.Sample.Pointers.LabArt;

namespace Salix.Sample.Pointers;

internal sealed class GesturesPage : LabPage
{
    private const double HoldSeconds = 0.65;
    private readonly PointerTracker _gesture = new();
    private Vector2 _offset;
    private Vector2 _grabOffset;
    private Vector2 _velocity;
    private double _lastMove;
    private double _lastTap = double.NegativeInfinity;
    private Vector2 _tapPosition;
    private bool _dragging;
    private bool _held;
    private float _progress;
    private int _color = 4;
    private string _status = "Ready";
    private Vector2 _rippleAt;
    private Timeline _ripple = new(0.52f);
    private Tween<Vector2> _return;

    public override void Update(InputContext input, Vector2 size, float dt)
    {
        _ripple.Update(dt);
        var limit = size / 2 - new Vector2(56, 98);
        if (!_gesture.IsOccupied && _velocity != Vector2.Zero)
        {
            _offset += _velocity * dt;
            _velocity *= MathF.Exp(-6 * dt);
            if (_velocity.Length() < 90 || Vector2.Clamp(_offset, -limit, limit) != _offset)
            {
                _offset = Vector2.Clamp(_offset, -limit, limit);
                ReturnHome();
            }
        }
        if (_return.IsRunning)
        {
            _return.Update(dt);
            _offset = _return.Value;
        }

        foreach (var change in _gesture.Process(input))
        {
            if (change.TryGetPress(out var press))
            {
                if (press.Position.Y < 0 || press.Button is not (null or MouseButton.Left) || !press.TryCapture()) continue;
                _grabOffset = _offset;
                _lastMove = press.TimestampSeconds;
                _velocity = default;
                _return.Stop();
                _dragging = _held = false;
                _status = "Press";
                continue;
            }
            if (!change.TryGetTracked(out var sample) || sample.Canceled)
            {
                Cancel();
                continue;
            }

            Vector2 movement = sample.Displacement;
            if (movement.Length() >= 10) _dragging = true;
            if (_dragging)
            {
                _status = "Drag";
                _offset = Vector2.Clamp(_grabOffset + movement, -limit, limit);
                if (sample.Delta != Vector2.Zero && sample.TimestampSeconds > _lastMove)
                {
                    float seconds = (float)(sample.TimestampSeconds - _lastMove);
                    _velocity = Vector2.Clamp(sample.Delta / seconds, new(-1400), new(1400));
                    _lastMove = sample.TimestampSeconds;
                }
            }
            if (!sample.TryGetEnded(out var ended)) continue;
            _progress = 0;
            if (_dragging)
            {
                _lastTap = double.NegativeInfinity;
                if (sample.TimestampSeconds - _lastMove <= 0.09 && _velocity.Length() > 360) _status = "Flick";
                else ReturnHome();
            }
            else
            {
                if (sample.DurationSeconds >= HoldSeconds || _held) Hold(sample.Position);
                else Tap(ended);
                ReturnHome();
            }
        }
        if (_gesture.TryGetActive(out var active))
        {
            _progress = _dragging ? 0 : (float)Math.Min(1, active.DurationSeconds / HoldSeconds);
            if (_progress >= 1) Hold(active.Position);
        }
    }

    private void Tap(PointerContact contact)
    {
        double gap = contact.StartTimestampSeconds - _lastTap;
        bool twice = gap is >= 0 and <= 0.32 && Vector2.Distance(contact.Position, _tapPosition) <= 36;
        if (twice) _color = (_color + 1) % Palette.Length;
        _status = twice ? "Double tap" : "Tap";
        _lastTap = twice ? double.NegativeInfinity : contact.TimestampSeconds;
        _tapPosition = _rippleAt = contact.Position;
        _ripple.Start();
    }

    private void Hold(Vector2 position)
    {
        if (_held) return;
        _held = true;
        _lastTap = double.NegativeInfinity;
        _status = "Long press";
        _rippleAt = position;
        _ripple.Start();
    }

    private void Cancel()
    {
        _progress = 0;
        _lastTap = double.NegativeInfinity;
        _status = "Canceled";
        ReturnHome();
    }

    private void ReturnHome()
    {
        _velocity = default;
        _return = Tween.FromTo(_offset, Vector2.Zero, 0.52f, Ease.BackOut);
        _return.Start();
    }

    public override void Draw(Canvas2D canvas, Vector2 size, LabArt art)
    {
        Grid(canvas, size);
        Vector4 color = Palette[_color];
        if (_ripple.IsRunning)
        {
            float t = _ripple.Progress;
            canvas.Ring(_rippleAt, 10 + 136 * Ease.QuadOut(t), 5, color with { W = 1 - t });
        }
        Canvas2D target = canvas.Translated(size / 2 + _offset).Scaled(1 + _progress * 0.14f);
        target.Ring(Vector2.Zero, 68, 68, color with { W = 0.15f });
        target.Ring(Vector2.Zero, 68, 3, color);
        target.Ring(Vector2.Zero, 80, 5, Vector4.One, _progress);
        for (int i = 0; i < 6; i++)
        {
            var ray = target.Rotated(i * MathF.Tau / 6);
            ray.Triangle(new(0, -48), new(15, -10), new(-15, -10), color);
        }
        target.Ring(Vector2.Zero, 12, 12, Vector4.One);
        art.Label(canvas, _status, size.X / 2, 13, 32, color, centered: true);
        art.Label(canvas, "Tap for ripples   /   Double tap for color", size.X / 2, size.Y - 61, 21, Vector4.One, size.X - 28, true);
        art.Hint(canvas, size, "Hold to fill   /   Drag and flick to spring back");
    }
}
