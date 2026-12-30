namespace Salix;

/// <summary>A vertex buffer.</summary>
public sealed class VertexBuffer : GraphicsResource
{
    public VertexBuffer(RenderingDevice device, uint sizeInBytes, ReadOnlySpan<byte> data = default, bool isDynamic = false)
        : base(device)
    {
        Handle = device.Backend.VertexBufferCreate(sizeInBytes, data, isDynamic);
        SizeInBytes = sizeInBytes;
    }

    public uint SizeInBytes { get; }

    public void UpdateData(uint offsetInBytes, ReadOnlySpan<byte> data)
        => Device.Backend.BufferUpdate(Handle, offsetInBytes, data);
}
