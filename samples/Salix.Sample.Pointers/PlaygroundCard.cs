using System.Drawing;
using System.Numerics;
using Salix.EC;
using Salix.Gameplay;
using Salix.Rendering;
using static Salix.Sample.Pointers.LabArt;

namespace Salix.Sample.Pointers;

internal sealed class PlaygroundCard : Entity2D, IGrabTarget
{
    private static readonly RectangleF Bounds = new(-78, -53, 156, 106);
    private readonly CanvasGesture _camera;
    private readonly RectangleF _stage;
    private readonly LabArt _art;
    private readonly Vector4 _color;
    private Vector2? _finger;
    private Vector2 _offset;
    private Tween<Vector2> _return;

    public string Name { get; }
    public bool Selected { get; set; }
    public bool Locked { get; set; }

    public PlaygroundCard(int number, CanvasGesture camera, RectangleF stage, LabArt art)
    {
        _camera = camera;
        _stage = stage;
        _art = art;
        _color = Palette[(number - 1) % Palette.Length];
        Name = $"Card {number}";
    }

    // Keep the grab point under a stationary finger even when another finger moves the camera.
    private Vector2 Center => _finger is Vector2 point ? _camera.ToWorld(point) + _offset : Position;

    public bool Contains(Vector2 world)
    {
        Vector2 local = world - Center;
        return Bounds.Contains(local.X, local.Y);
    }

    public void Grab(Vector2 point)
    {
        _return.Stop();
        _offset = Position - _camera.ToWorld(point);
        _finger = point;
    }

    public void Move(Vector2 point) => _finger = point;

    public void End(bool canceled)
    {
        Vector2 origin = Position;
        Position = Center;
        Vector2 point = _finger!.Value;
        _finger = null;
        if (canceled || !_stage.Contains(point.X, point.Y))
        {
            _return = Tween.FromTo(Position, origin, 0.36f, Ease.BackOut);
            _return.Start();
        }
    }

    public override void Update(in UpdateContext context)
    {
        if (!_return.IsRunning) return;
        _return.Update(context.DeltaTimeF);
        Position = _return.Value;
    }

    public override void Draw(Canvas2D canvas)
    {
        Canvas2D card = canvas.Translated(Center);
        Vector4 color = Locked ? Muted : _color;
        card.Translated(5, 8).Rectangle(Bounds, new Vector4(0, 0, 0, 0.4f));
        card.Rectangle(Bounds, Panel);
        card.Rectangle(Bounds, color with { W = _finger is null ? 0.1f : 0.32f });
        card.RectangleOutline(Bounds, Selected ? Vector4.One : color, Selected ? 3 : 1.5f);
        card.Rectangle(new(-63, -38), new(45, 6), color);
        _art.Label(card, Name, -64, -22, 27, Vector4.One, 95);
        _art.Label(card, Locked ? "LOCKED" : _finger is null ? "READY" : "DRAG", -63, 17, 16, color);
        Ring(card.Translated(44, 16), 20, 5, color);
        Ring(card.Translated(44, 16), 9, 9, color);
    }
}
