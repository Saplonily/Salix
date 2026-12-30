namespace Salix;

/// <summary>A texture whose initial and updated pixels are uploaded verbatim.</summary>
public abstract class Texture : GraphicsResource
{
    private protected Texture(RenderingDevice device, TextureType type, TextureFormat format,
        ReadOnlySpan<byte> initialPixelData)
        : base(device)
    {
        if (format.Type != type)
        {
            throw new ArgumentException(SR.TextureTypeMismatch, nameof(format));
        }

        Format = format;
        Handle = device.Backend.TextureCreate(format, initialPixelData);
    }

    public TextureFormat Format { get; }
    public int Width => Format.Width;
    public int Height => Format.Height;
}
