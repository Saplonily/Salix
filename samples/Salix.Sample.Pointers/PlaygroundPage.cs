using System.Drawing;
using System.Numerics;
using Salix.Actions;
using Salix.EC;
using Salix.Rendering;
using static Salix.Sample.Pointers.LabArt;

namespace Salix.Sample.Pointers;

internal sealed class PlaygroundPage : LabPage
{
    private readonly Scene _scene = new();
    private readonly Interaction _interaction;

    public PlaygroundPage(Vector2 size, LabArt art)
    {
        _interaction = _scene.Add(new Interaction(size, art));
        _interaction.AddCard(new(-90, -48));
        _interaction.AddCard(Vector2.Zero);
        _interaction.AddCard(new(90, 48));
    }

    public override void Dispose() => _scene.Dispose();

    public override void Update(InputContext input, Vector2 size, float dt) => _scene.Update(new UpdateContext(dt, input));

    private static RectangleF Button(int i) => new(16 + 90 * i, 8, 84, 42);
    private static RectangleF Stage(Vector2 size) => new(0, 58, size.X, size.Y - 100);

    public override void Draw(Canvas2D canvas, Vector2 size, LabArt art)
    {
        var camera = _interaction.Camera;
        Canvas2D stage = canvas.Clipped(Stage(size));
        Canvas2D world = stage.Transformed(camera.Transform);
        Grid(world.Translated(-size), size * 2);
        world.Line(new(-size.X, 0), new(size.X, 0), Rule);
        world.Line(new(0, -size.Y), new(0, size.Y), Rule);
        _scene.Draw2D(world);
        camera.DrawGrips(stage);
        foreach (var (target, contact) in _interaction.Pointers.Active)
        {
            Vector2 p = contact.Position;
            Vector4 color = Color(contact);
            if (target is PlaygroundCard) Marker(stage.Translated(p), 21, color);
            float x = Math.Clamp(p.X, 74, size.X - 74);
            float y = p.Y < 122 ? p.Y + 30 : p.Y - 56;
            stage.Rectangle(new(x - 70, y - 2), new(140, 28), Panel);
            art.Label(stage, $"#{contact.Id.Value}  /  {target.Name}", x, y, 22, color, 130, true);
        }

        PlaygroundCard? selected = _interaction.Selected;
        DrawButton(0, "Add", Palette[0]);
        DrawButton(1, selected?.Locked == true ? "Unlock" : "Lock", Palette[2]);
        DrawButton(2, "Delete", Coral);
        art.Label(canvas, $"{selected?.Name ?? "None"}   /   Slots  {_interaction.Pointers.Count}", 298, 18, 22, Vector4.One, size.X - 314);
        art.Hint(canvas, size, "Drag cards   /   Pan or pinch empty space   /   Drop outside to undo");

        void DrawButton(int index, string title, Vector4 color)
        {
            var bounds = Button(index);
            if (index != 0 && selected is null) color = Muted;
            canvas.Rectangle(bounds, color with { W = 0.14f });
            art.Label(canvas, title, bounds.Left + 42, 18, 22, color, 78, true);
        }
    }

    private sealed class Interaction : SceneComponent, IUpdate, ISceneCleanup
    {
        private readonly Vector2 _size;
        private readonly LabArt _art;
        private int _nextCard;
        private int _order;
        public CanvasGesture Camera { get; }
        public PointerTracker<IGrabTarget> Pointers { get; } = new(ReferenceEqualityComparer.Instance);
        public PlaygroundCard? Selected { get; private set; }

        public Interaction(Vector2 size, LabArt art)
        {
            _size = size;
            _art = art;
            Camera = new CanvasGesture(size);
        }

        public void Cleanup() => Pointers.Reset();

        public void Update(in UpdateContext context)
        {
            var input = context.Input;
            if (input.IsKeyPressed(KeyCode.N)) AddCard(Camera.ToWorld(_size / 2));
            if (input.IsKeyPressed(KeyCode.L)) ToggleLock();
            if (input.IsKeyPressed(KeyCode.Delete)) Delete();
            foreach (var change in Pointers.Process(input))
            {
                if (!change.TryGetPress(out var press))
                {
                    IGrabTarget.Continue(change);
                    continue;
                }
                if (press.Button is not (null or MouseButton.Left)) continue;
                Vector2 point = press.Position;
                if (Button(0).Contains(point.X, point.Y)) AddCard(Camera.ToWorld(_size / 2));
                else if (Button(1).Contains(point.X, point.Y)) ToggleLock();
                else if (Button(2).Contains(point.X, point.Y)) Delete();
                else if (Stage(_size).Contains(point.X, point.Y))
                {
                    PlaygroundCard? card = Pick(Camera.ToWorld(point));
                    if (card is null) Camera.Capture(press);
                    else
                    {
                        Select(card);
                        if (!card.Locked && press.TryCapture(card)) card.Grab(point);
                    }
                }
            }
            Camera.Update(input, context.DeltaTimeF);
        }

        private PlaygroundCard? Pick(Vector2? point)
        {
            PlaygroundCard? top = null;
            foreach (var card in Scene!.GetEntities<PlaygroundCard>())
            {
                if (!card.Visible || (top is not null && card.Order <= top.Order)) continue;
                if (point is null || card.Contains(point.Value)) top = card;
            }
            return top;
        }

        private void Select(PlaygroundCard? card)
        {
            if (Selected is not null) Selected.Selected = false;
            Selected = card;
            if (card is null) return;
            card.Selected = true;
            card.Order = ++_order;
        }

        public void AddCard(Vector2 position)
        {
            Select(Scene!.Add(new PlaygroundCard(++_nextCard, Camera, Stage(_size), _art) { Position = position }));
        }

        private void ToggleLock()
        {
            if (Selected is null) return;
            if (Pointers.Release(Selected)) Selected.End(canceled: true);
            Selected.Locked = !Selected.Locked;
        }

        private void Delete()
        {
            if (Selected is null) return;
            Pointers.Release(Selected);
            // Scene removal is deferred. Later presses in this window must already hit the card underneath.
            Selected.Visible = false;
            Scene!.Remove(Selected);
            Select(Pick(null));
        }
    }
}
