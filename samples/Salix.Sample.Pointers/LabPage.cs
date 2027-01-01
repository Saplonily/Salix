using System.Drawing;
using System.Numerics;
using Salix.Rendering;

namespace Salix.Sample.Pointers;

internal abstract class LabPage : IDisposable
{
    public virtual void Dispose() { }
    public abstract void Update(InputContext input, Vector2 size, float dt);
    public abstract void Draw(Canvas2D canvas, Vector2 size, LabArt art);

    public static bool Clicked(PointerContact contact, RectangleF bounds)
        => contact.Released && contact.Button is null or MouseButton.Left
            && bounds.Contains(contact.StartPosition.X, contact.StartPosition.Y)
            && bounds.Contains(contact.Position.X, contact.Position.Y);
}
