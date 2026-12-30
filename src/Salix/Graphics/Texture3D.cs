namespace Salix;

public sealed class Texture3D : Texture
{
    public Texture3D(RenderingDevice device, TextureFormat format, ReadOnlySpan<byte> initialPixelData = default)
        : base(device, TextureType.Texture3D, format, initialPixelData)
    {
    }

    public void UpdateData(ReadOnlySpan<byte> pixelData, uint mipmap = 0)
        => Device.Backend.TextureUpdate(Handle, 0, mipmap, pixelData);
}

