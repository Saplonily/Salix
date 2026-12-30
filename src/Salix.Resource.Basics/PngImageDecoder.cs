using Salix;
using StbImageSharp;
using StbColorComponents = StbImageSharp.ColorComponents;

namespace Salix.Resource;

/// <summary>
/// Decodes a PNG (and the other formats StbImage supports) into <see cref="RawImageData"/> with top-row-first, tightly
/// packed RGBA8 pixels. StbImage performs no gamma conversion, so the bytes hold the values stored in the file; the
/// caller selects how those bytes are interpreted by choosing the decoder's output format.
/// </summary>
public sealed class PngImageDecoder : IResourceDecoder<RawImageData>
{
    /// <summary>Data format produced by this decoder.</summary>
    public DataFormat Format { get; }

    /// <summary>Creates a decoder that reports <paramref name="format"/> as the decoded pixel format.</summary>
    /// <param name="format">One of <see cref="DataFormat.R8G8B8A8Unorm"/> or <see cref="DataFormat.R8G8B8A8Srgb"/>.</param>
    public PngImageDecoder(DataFormat format = DataFormat.R8G8B8A8Srgb)
    {
        if (format is not (DataFormat.R8G8B8A8Unorm or DataFormat.R8G8B8A8Srgb))
        {
            throw new ArgumentOutOfRangeException(nameof(format), format, "Only RGBA8 formats are supported.");
        }

        Format = format;
    }

    /// <inheritdoc />
    public RawImageData Decode(ReadOnlySpan<byte> rawBytes)
    {
        if (rawBytes.IsEmpty)
        {
            throw new InvalidDataException(SR.EmptyImageData);
        }

        // FromMemory only accepts a byte array, so the span is copied once here.
        ImageResult result;

        try
        {
            result = ImageResult.FromMemory(rawBytes.ToArray(), StbColorComponents.RedGreenBlueAlpha);
        }
        catch (Exception exception) when (exception is not InvalidDataException)
        {
            throw new InvalidDataException(SR.ImageDecodeFailed(exception.Message), exception);
        }

        if (result.Data is null || result.Width <= 0 || result.Height <= 0)
        {
            throw new InvalidDataException(SR.ImageDecodeFailed("the image has no pixel data"));
        }

        return new RawImageData(result.Width, result.Height, Format, result.Data);
    }
}
