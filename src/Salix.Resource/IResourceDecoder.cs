namespace Salix.Resource;

/// <summary>
/// Decodes a raw byte stream into a plain data object. Decoders are pure and never touch the rendering device, so the
/// same decoder serves file, archive, or network sources.
/// </summary>
/// <typeparam name="TOutput">Type produced by the decoder, such as <see cref="RawImageData"/>.</typeparam>
public interface IResourceDecoder<TOutput>
{
    /// <summary>Decodes <paramref name="rawBytes"/> into <typeparamref name="TOutput"/>.</summary>
    TOutput Decode(ReadOnlySpan<byte> rawBytes);
}
