using Salix.EC;
using Salix.IO;
using Salix.Rendering;
using Salix.Resource;

namespace Salix.Sample.Skytrail;

public sealed class SkytrailGame : ECGame
{
    public const int FixedRate = 120;
    private readonly IBlobSource<string> _assets;
    private readonly bool _touchControls;
    private ContentManager<string>? _content;

    public SkytrailGame(IBlobSource<string> assets, bool touchControls = false)
    {
        _assets = assets;
        _touchControls = touchControls;
    }

    protected override Scene LoadScene()
    {
        _content = new(config => config.UseRendering2D(RenderingDevice, _assets));
        var renderer = _content.Own(new Renderer2D(RenderingDevice));
        var art = new Artwork(_content.Load<SpriteSet>("sprites"), _content.Load<BitmapFont>("hud"));
        var world = _content.Own(new RenderTarget2D(RenderingDevice, Trail.ViewWidth, Trail.ViewHeight));
        var support = RenderingDevice.GetTextureSupport(
            TextureFormat.ColorAttachment(Trail.ViewWidth, Trail.ViewHeight, DataFormat.R32G32B32A32Float) with
            {
                Usage = TextureUsageBits.ColorAttachment | TextureUsageBits.Sampling
            });
        var bloomFormat = support is { CanCreate: true, CanBlend: true, CanFilterLinearly: true }
            ? DataFormat.R32G32B32A32Float : DataFormat.R8G8B8A8Unorm;
        var glow = _content.Own(new RenderTarget2D(RenderingDevice, Trail.ViewWidth, Trail.ViewHeight, bloomFormat));
        var bloomPing = _content.Own(new RenderTarget2D(RenderingDevice, Trail.ViewWidth, Trail.ViewHeight, bloomFormat));
        var bloomPong = _content.Own(new RenderTarget2D(RenderingDevice, Trail.ViewWidth, Trail.ViewHeight, bloomFormat));
        var glowMaterial = new GlowMaterial(
            _content.Load<CanvasShader>("glow"),
            _content.Load<CanvasShader>("bloom-blur"));
        return new Trail(renderer, art, world, glow, bloomPing, bloomPong, glowMaterial, _touchControls);
    }

    protected override void UnloadContent() => _content?.Dispose();
}
