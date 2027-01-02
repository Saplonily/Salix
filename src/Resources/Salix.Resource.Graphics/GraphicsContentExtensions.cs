using Salix.IO;

namespace Salix.Resource;

/// <summary>Default graphics loaders and blob layouts for the Salix asset pipeline.</summary>
public static class GraphicsContentExtensions
{
    /// <summary>Registers sRGB color textures, texture atlases and linked shader programs.</summary>
    public static ContentConfiguration<string> UseGraphics(this ContentConfiguration<string> config,
        RenderingDevice device, IBlobSource<string> source)
    {
        ArgumentNullException.ThrowIfNull(config);
        PngImageDecoder decoder = new();
        return config.AddLoader(source, new Texture2DLoader(device, decoder).Load)
            .AddLoader(source.AtlasParts(), new TextureAtlasLoader(device, decoder).Load)
            .AddLoader(source.MapKeys(static (string key) => key + ".shader"), new ShaderProgramLoader(device).Load);
    }

    /// <summary>Uses the image path as the atlas key and a matching .txt file for its regions.</summary>
    public static IBlobSource<(string Key, AtlasPart Part)> AtlasParts(this IBlobSource<string> source)
        => source.MapKeys(static ((string Key, AtlasPart Part) part) => part.Part switch
        {
            AtlasPart.Image => part.Key,
            AtlasPart.Regions => Path.ChangeExtension(part.Key, ".txt"),
            _ => throw new ArgumentOutOfRangeException(nameof(part))
        });
}
