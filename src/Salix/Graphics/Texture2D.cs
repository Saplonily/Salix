namespace Salix;

public sealed class Texture2D : Texture
{
    public Texture2D(RenderingDevice device, int width, int height, DataFormat format = DataFormat.R8G8B8A8Srgb,
        ReadOnlySpan<byte> initialPixelData = default, TextureUsageBits usage = TextureUsageBits.Sampling | TextureUsageBits.CanUpdate)
        : this(device, new TextureFormat(format, width, height, Usage: usage), initialPixelData)
    {
    }

    public Texture2D(RenderingDevice device, TextureFormat format, ReadOnlySpan<byte> initialPixelData = default)
        : base(device, TextureType.Texture2D, format, initialPixelData)
    {
    }

    public void UpdateData(ReadOnlySpan<byte> pixelData, uint mipmap = 0)
        => Device.Backend.TextureUpdate(Handle, 0, mipmap, pixelData);
}

