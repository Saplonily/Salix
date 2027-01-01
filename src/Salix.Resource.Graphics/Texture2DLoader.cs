using Salix.IO;

namespace Salix.Resource;

/// <summary>
/// Loads a texture in the decoder's declared format, premultiplying straight RGBA8 colors by default.
/// The caller owns the returned <see cref="Texture2D"/>.
/// </summary>
public sealed class Texture2DLoader
{
    private readonly RenderingDevice _device;
    private readonly IResourceDecoder<RawImageData> _decoder;
    private readonly TextureLoadMode _mode;

    /// <param name="device">Device the texture is created on.</param>
    /// <param name="decoder">Decoder that supplies the pixels and their format.</param>
    /// <param name="mode">How to prepare decoded pixels for upload. Defaults to premultiplying straight RGBA8 colors.</param>
    public Texture2DLoader(RenderingDevice device, IResourceDecoder<RawImageData> decoder,
        TextureLoadMode mode = TextureLoadMode.PremultiplyAlpha)
    {
        ArgumentNullException.ThrowIfNull(device);
        ArgumentNullException.ThrowIfNull(decoder);
        if (mode is not (TextureLoadMode.PremultiplyAlpha or TextureLoadMode.Preserve))
        {
            throw new ArgumentOutOfRangeException(nameof(mode), mode, SR.InvalidTextureLoadMode);
        }

        _device = device;
        _decoder = decoder;
        _mode = mode;
    }

    public Texture2D Load<TKey>(TKey key, IBlobSource<TKey> source)
    {
        ArgumentNullException.ThrowIfNull(source);

        RawImageData image = _decoder.Decode(source.ReadAllBytes(key));
        byte[] pixels = image.Pixels;
        if (_mode == TextureLoadMode.PremultiplyAlpha)
        {
            // A decoder can return the same pixel buffer for multiple loads.
            pixels = image.Pixels.AsSpan().ToArray();
            TexturePixels.PremultiplyAlpha(pixels, image.Format);
        }

        return new Texture2D(_device, image.Width, image.Height, image.Format, pixels);
    }
}
