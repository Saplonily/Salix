using Salix.EC;
using Salix.Rendering;
using Salix.Resource;

namespace Salix.Sample.Skytrail;

internal sealed class SkytrailGame : ECGame
{
    private ContentManager<string>? _content;

    public static void Main()
    {
        using SalixApplication application = SalixDesktop.CreateBuilder()
            .ConfigureWindow(window =>
            {
                window.Title = "Salix · Skytrail";
                window.Width = Trail.ViewWidth * 2;
                window.Height = Trail.ViewHeight * 2;
            })
            .ConfigureLoop(loop => loop.FixedUpdateRate = 120)
            .Build();
        application.Run(new SkytrailGame());
    }

    protected override Scene LoadScene()
    {
        var source = new FileSystemBlobSource(Path.Combine(AppContext.BaseDirectory, "Content"));
        _content = new(config => config.UseRendering2D(RenderingDevice, source));
        var renderer = _content.Own(new Renderer2D(RenderingDevice));
        var art = new Artwork(_content.Load<SpriteSet>("sprites"), _content.Load<BitmapFont>("hud"));
        var world = _content.Own(new RenderTarget2D(RenderingDevice, Trail.ViewWidth, Trail.ViewHeight));
        var glow = _content.Own(new RenderTarget2D(RenderingDevice, Trail.ViewWidth, Trail.ViewHeight,
            DataFormat.R32G32B32A32Float));
        var bloomPing = _content.Own(new RenderTarget2D(RenderingDevice, Trail.ViewWidth, Trail.ViewHeight,
            DataFormat.R32G32B32A32Float));
        var bloomPong = _content.Own(new RenderTarget2D(RenderingDevice, Trail.ViewWidth, Trail.ViewHeight,
            DataFormat.R32G32B32A32Float));
        var glowMaterial = new GlowMaterial(
            _content.Load<CanvasShader>("glow"),
            _content.Load<CanvasShader>("bloom-blur"));
        return new Trail(renderer, art, world, glow, bloomPing, bloomPong, glowMaterial);
    }

    protected override void UnloadContent() => _content?.Dispose();
}
