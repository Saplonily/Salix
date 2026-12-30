using Salix.Rendering;

namespace Salix.EC;

internal sealed class DrawIndex : ISceneIndex
{
    private sealed class Layer
    {
        internal readonly QueryView<Entity2D> Entities = new();
        internal bool Dirty;
    }

    private readonly Dictionary<DrawChannel, Layer> _layers = [];

    public void Add(object member)
    {
        if (member is Entity2D entity)
        {
            if (!_layers.TryGetValue(entity.DrawChannel, out Layer? layer))
            {
                layer = new();
                _layers.Add(entity.DrawChannel, layer);
            }

            layer.Entities.Items.Add(entity);
            layer.Dirty = true;
        }
    }

    public void Remove(object member)
    {
        if (member is Entity2D entity)
        {
            Layer layer = _layers[entity.DrawChannel];
            layer.Entities.Remove(entity);
            if (layer.Entities.Count == 0)
            {
                _layers.Remove(entity.DrawChannel);
            }
        }
    }

    internal void Invalidate(DrawChannel channel) => _layers[channel].Dirty = true;

    internal void Draw(Canvas2D canvas, DrawChannel channel)
    {
        if (!_layers.TryGetValue(channel, out Layer? layer))
        {
            return;
        }

        if (layer.Dirty)
        {
            layer.Entities.Items.Sort(static (left, right) =>
            {
                int result = left.Order.CompareTo(right.Order);
                return result != 0 ? result : left.RegistrationOrder.CompareTo(right.RegistrationOrder);
            });
            layer.Dirty = false;
        }

        foreach (Entity2D entity in layer.Entities)
        {
            if (entity.Visible)
            {
                entity.Draw(canvas);
            }
        }
    }
}

