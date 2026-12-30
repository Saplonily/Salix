namespace Salix;

/// <summary>A uniform buffer.</summary>
public sealed class UniformBuffer : GraphicsResource
{
    public UniformBuffer(RenderingDevice device, uint sizeInBytes, ReadOnlySpan<byte> data = default)
        : base(device)
    {
        Handle = device.Backend.UniformBufferCreate(sizeInBytes, data);
        SizeInBytes = sizeInBytes;
    }

    public uint SizeInBytes { get; }

    public void UpdateData(uint offsetInBytes, ReadOnlySpan<byte> data)
        => Device.Backend.BufferUpdate(Handle, offsetInBytes, data);
}

