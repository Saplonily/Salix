using System.Numerics;
using Salix.Rendering;

namespace Salix.EC;

public class Entity2D : Entity, IDraw2D
{
    private int _order;
    private DrawChannel _channel = DrawChannel.Default;

    public Vector2 Position { get; set; }
    public bool Visible { get; set; } = true;

    public int Order
    {
        get => _order;
        set
        {
            Scene?.RequireMutable();
            if (_order != value)
            {
                _order = value;
                Scene?.Tracker.FindIndex<DrawIndex>()?.Invalidate(_channel);
            }
        }
    }

    public DrawChannel DrawChannel
    {
        get => _channel;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            Scene?.RequireMutable();
            if (_channel != value)
            {
                DrawIndex? index = Scene?.Tracker.FindIndex<DrawIndex>();
                index?.Remove(this);
                _channel = value;
                index?.Add(this);
            }
        }
    }

    /// <summary>Draws visible components in attachment order using the supplied canvas without translating it.</summary>
    public virtual void Draw(Canvas2D canvas)
    {
        if (AttachedComponents is not null)
        {
            foreach (Component component in AttachedComponents)
            {
                if (component is IDraw2D drawable && drawable.Visible)
                {
                    drawable.Draw(canvas);
                }
            }
        }
    }
}
