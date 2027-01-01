using System.Numerics;
using Salix.Actions;
using Salix.Gameplay;
using Salix.Rendering;
using static Salix.Sample.Pointers.LabArt;

namespace Salix.Sample.Pointers;

internal sealed class ControllerPage : LabPage
{
    private const float Travel = 52;
    private enum Control { Stick, Action }
    private readonly PointerTracker<Control> _controls = new();
    private Vector2 _base;
    private Vector2 _movement;
    private Vector2 _player;
    private float _charge;
    private float _power;
    private Timeline _jump = new(0.56f);
    private Timeline _pulse = new(0.62f);
    private Vector2 _pulseOrigin;

    private static Vector2 A(Vector2 size) => size - new Vector2(80, 115);
    private static Vector2 B(Vector2 size) => size - new Vector2(170, 195);
    private static Vector2 Home(Vector2 size) => new(size.X / 2, size.Y * 0.36f);

    public override void Update(InputContext input, Vector2 size, float dt)
    {
        _jump.Update(dt);
        _pulse.Update(dt);
        foreach (var change in _controls.Process(input))
        {
            if (change.TryGetPress(out var press))
            {
                if (press.Position.Y < 0 || press.Button is not (null or MouseButton.Left)) continue;
                if (Vector2.Distance(press.Position, A(size)) < 52) press.TryCapture(Control.Action);
                else if (Vector2.Distance(press.Position, B(size)) < 43) _jump.Start();
                else if (press.Position.X < size.X / 2) press.TryCapture(Control.Stick);
            }
            else if (change.TryGetTracked(out var pointer) && pointer.Slot == Control.Action && pointer.Released)
            {
                _power = Charge(pointer.DurationSeconds);
                _pulseOrigin = Home(size) + _player;
                _pulse.Start();
            }
        }

        _charge = _controls.TryGetActive(Control.Action, out var held) ? Charge(held.DurationSeconds) : 0;
        _movement = new Vector2((input.IsKeyDown(KeyCode.D) ? 1 : 0) - (input.IsKeyDown(KeyCode.A) ? 1 : 0),
            (input.IsKeyDown(KeyCode.S) ? 1 : 0) - (input.IsKeyDown(KeyCode.W) ? 1 : 0));
        if (_controls.TryGetActive(Control.Stick, out var drag))
        {
            _base = drag.StartPosition;
            _movement = drag.Displacement / Travel;
        }
        if (_movement.LengthSquared() > 1) _movement = Vector2.Normalize(_movement);
        Vector2 margin = new(30, 60);
        _player = Vector2.Clamp(_player + _movement * (dt * 185), margin - Home(size), size - margin - Home(size));
    }

    private static float Charge(double duration) => Math.Min(1, (float)duration / 1.2f);

    public override void Draw(Canvas2D canvas, Vector2 size, LabArt art)
    {
        Grid(canvas, size);
        canvas.Line(new(size.X / 2, 54), new(size.X / 2, size.Y - 46), Rule);
        Vector2 p = Home(size) + _player;
        if (_pulse.IsRunning)
        {
            float t = _pulse.Progress;
            canvas.Ring(_pulseOrigin, 26 + (78 + 174 * _power) * t, 7 - 5 * t, Palette[2] with { W = 1 - t });
        }
        float jump = _jump.IsRunning ? float.SinPi(_jump.Progress) : 0;
        canvas.Translated(p + new Vector2(0, 24)).Scaled(new Vector2(1, 0.28f)).Rectangle(new(-24, -10), new(48, 20), Rule);
        Canvas2D bot = canvas.Translated(p - new Vector2(0, 44 * jump)).Rotated(_movement.X * 0.18f).Scaled(1 + 0.22f * jump);
        bot.Ring(Vector2.Zero, 32 + _charge * 28, 4, Palette[2] with { W = _charge });
        bot.Rectangle(new(-22, -18), new(44, 36), Palette[2]);
        bot.Rectangle(new(-17, -12), new(34, 21), Panel);
        bot.Rectangle(new(-10, -7), new(5, 10), Vector4.One);
        bot.Rectangle(new(5, -7), new(5, 10), Vector4.One);
        bot.Line(new(0, -16), new(0, -26), Palette[2], 3);
        bot.Ring(new(0, -27), 4, 4, Palette[0]);

        Canvas2D stick = canvas.Translated(_controls.IsOccupied(Control.Stick) ? _base : new Vector2(96, size.Y - 136));
        stick.Ring(Vector2.Zero, 74, 74, Palette[0] with { W = 0.08f });
        stick.Ring(Vector2.Zero, 74, 2, Palette[0]);
        stick.Ring(_movement * Travel, 21, 21, Palette[0]);
        Button(A(size), 47, "A", Palette[2], _controls.IsOccupied(Control.Action));
        Button(B(size), 38, "B", Palette[1], _jump.IsRunning);
        canvas.Ring(A(size), 54, 5, Palette[2], _charge);
        art.Label(canvas, $"Stick   {_movement.X:F2} / {_movement.Y:F2}       Charge   {_charge:P0}", size.X / 2, 12, 22, Palette[2], size.X - 32, true);
        art.Hint(canvas, size, "Left pad or WASD: move    /    Hold A: pulse    /    B: hop");

        void Button(Vector2 point, float radius, string letter, Vector4 color, bool down)
        {
            Canvas2D button = canvas.Translated(point).Scaled(down ? 0.92f : 1);
            button.Ring(Vector2.Zero, radius, radius, color with { W = down ? 0.4f : 0.12f });
            button.Ring(Vector2.Zero, radius, 3, color);
            art.Label(button, letter, 0, -18, 36, color, centered: true);
        }
    }
}
