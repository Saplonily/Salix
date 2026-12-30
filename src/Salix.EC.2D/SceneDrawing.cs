using Salix.Rendering;

namespace Salix.EC;

public static class SceneDrawing
{
    /// <summary>Draws only the default channel.</summary>
    public static void Draw2D(this Scene scene, Canvas2D canvas) => scene.Draw2D(canvas, DrawChannel.Default);

    /// <summary>Draws the requested channel in ascending order, breaking ties by scene registration order.</summary>
    public static void Draw2D(this Scene scene, Canvas2D canvas, DrawChannel channel)
    {
        ArgumentNullException.ThrowIfNull(scene);
        ArgumentNullException.ThrowIfNull(channel);
        using var scope = scene.EnterDrawing();
        scene.Tracker.Index<DrawIndex>().Draw(canvas, channel);
    }
}
