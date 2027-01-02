using Salix.IO;
using Salix.Resource;

namespace Salix.Rendering;

public static class RenderingContentExtensions
{
    /// <summary>Registers graphics, sprite set, bitmap font and Canvas shader loaders for the default asset layout.</summary>
    public static ContentConfiguration<string> UseRendering2D(this ContentConfiguration<string> config,
        RenderingDevice device, IBlobSource<string> source)
        => config.UseGraphics(device, source).UseSpriteSets(device, source).UseBitmapFonts(device, source).UseCanvasShaders(device, source);

    public static ContentConfiguration<string> UseCanvasShaders(this ContentConfiguration<string> config,
        RenderingDevice device, IBlobSource<string> source)
    {
        ArgumentNullException.ThrowIfNull(config);
        return config.AddLoader(source.MapKeys(static (string key) => key + ".canvasshader"), new CanvasShaderLoader(device).Load);
    }

    public static ContentConfiguration<string> UseSpriteSets(this ContentConfiguration<string> config,
        RenderingDevice device, IBlobSource<string> source)
    {
        ArgumentNullException.ThrowIfNull(config);
        return config.AddLoader(source.SpriteSetParts(), new SpriteSetLoader(device).Load);
    }

    /// <summary>Maps a set key to its descriptor and either the atlas page or individual named images.</summary>
    public static IBlobSource<(string Key, SpriteSetPart Part, string? Name)> SpriteSetParts(this IBlobSource<string> source)
        => source.MapKeys(static ((string Key, SpriteSetPart Part, string? Name) part) => part.Part switch
        {
            SpriteSetPart.Metadata => part.Key + ".sprites",
            SpriteSetPart.Atlas => part.Key + ".png",
            SpriteSetPart.Image => $"{part.Key}/{part.Name}.png",
            _ => throw new ArgumentOutOfRangeException(nameof(part))
        });

    public static ContentConfiguration<string> UseBitmapFonts(this ContentConfiguration<string> config,
        RenderingDevice device, IBlobSource<string> source)
    {
        ArgumentNullException.ThrowIfNull(config);
        return config.AddLoader(source.BitmapFontParts(), new BitmapFontLoader(device).Load);
    }

    /// <summary>Maps a logical font key to its image and combined glyph descriptor.</summary>
    public static IBlobSource<(string Key, BitmapFontPart Part)> BitmapFontParts(this IBlobSource<string> source)
        => source.MapKeys(static ((string Key, BitmapFontPart Part) part) => part.Part switch
        {
            BitmapFontPart.Image => part.Key + ".png",
            BitmapFontPart.Metadata => part.Key + ".font",
            _ => throw new ArgumentOutOfRangeException(nameof(part))
        });
}
