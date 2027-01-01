using System.Text;
using Salix.IO;

namespace Salix.Resource;

/// <summary>Builds an owning texture atlas from its image and UTF-8 region table.</summary>
public sealed class TextureAtlasLoader
{
    private readonly Texture2DLoader _textureLoader;

    /// <param name="device">Device the atlas texture is created on.</param>
    /// <param name="decoder">Decoder that turns the atlas image bytes into pixels.</param>
    /// <param name="mode">How to prepare decoded pixels for upload. Defaults to premultiplying straight RGBA8 colors.</param>
    public TextureAtlasLoader(RenderingDevice device, IResourceDecoder<RawImageData> decoder,
        TextureLoadMode mode = TextureLoadMode.PremultiplyAlpha)
    {
        _textureLoader = new Texture2DLoader(device, decoder, mode);
    }

    public TextureAtlas Load<TKey>(TKey key, IBlobSource<(TKey Key, AtlasPart Part)> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        string text = Encoding.UTF8.GetString(source.ReadAllBytes((key, AtlasPart.Regions)));
        var regions = TextureAtlasMetadata.Parse(text);
        return new TextureAtlas(_textureLoader.Load((key, AtlasPart.Image), source), regions);
    }
}
