namespace Salix;

public sealed class TextureCube : Texture
{
    public TextureCube(RenderingDevice device, TextureFormat format, ReadOnlySpan<byte> initialPixelData = default)
        : base(device, TextureType.TextureCube, format, initialPixelData)
    {
    }

    public void UpdateData(ReadOnlySpan<byte> pixelData, uint layer, uint mipmap = 0)
        => Device.Backend.TextureUpdate(Handle, layer, mipmap, pixelData);
}

