using Salix.EC;
using Salix.Rendering;
using Salix.Resource;

namespace Salix.Sample.FlappyBird;

/// <summary>
/// Side-scrolling mini game on a fixed 480×720 design resolution: flap with Space or the left mouse button,
/// scores by passing through pipes, and ends when hitting a pipe or the ground.
/// </summary>
public sealed class FlappyBirdGame : ECGame
{
    private ContentManager<string> _content = null!;

    protected override Scene Load(SalixContext context)
    {
        FileSystemBlobSource source = new(Path.Combine(AppContext.BaseDirectory, "Content"));
        _content = new(config => config.UseRendering2D(context.RenderingDevice, source));
        Renderer2D renderer = _content.Own(new Renderer2D(context.RenderingDevice));
        FlightArt art = new(_content.Load(GameAssets.Sprites), _content.Load(GameAssets.HudFont));
        return new FlightScene(renderer, art);
    }

    protected override void Unload(SalixContext context) => _content?.Dispose();
}
