namespace Salix;

/// <summary>An index buffer.</summary>
public sealed class IndexBuffer : GraphicsResource
{
    public IndexBuffer(
        RenderingDevice device,
        uint sizeInBytes,
        IndexBufferFormat format = IndexBufferFormat.UInt32,
        ReadOnlySpan<byte> data = default,
        bool isDynamic = false)
        : base(device)
    {
        Handle = device.Backend.IndexBufferCreate(sizeInBytes, format, data, isDynamic);
        SizeInBytes = sizeInBytes;
        Format = format;
    }

    public uint SizeInBytes { get; }
    public IndexBufferFormat Format { get; }

    public void UpdateData(uint offsetInBytes, ReadOnlySpan<byte> data)
        => Device.Backend.BufferUpdate(Handle, offsetInBytes, data);
}

