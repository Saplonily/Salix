namespace Salix;

public sealed class Texture2DArray : Texture
{
    public Texture2DArray(RenderingDevice device, TextureFormat format, ReadOnlySpan<byte> initialPixelData = default)
        : base(device, TextureType.Texture2DArray, format, initialPixelData)
    {
    }

    public void UpdateData(ReadOnlySpan<byte> pixelData, uint layer, uint mipmap = 0)
        => Device.Backend.TextureUpdate(Handle, layer, mipmap, pixelData);
}

