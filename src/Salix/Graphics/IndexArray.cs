namespace Salix;

/// <summary>An element-aligned window on an index buffer.</summary>
public sealed class IndexArray : GraphicsResource
{
    public IndexArray(RenderingDevice device, IndexBuffer indexBuffer, uint offsetInBytes, uint indexCount)
        : base(device)
    {
        ResourceId buffer = device.HandleOf(indexBuffer);
        uint stride = indexBuffer.Format == IndexBufferFormat.UInt16 ? (uint)sizeof(ushort) : sizeof(uint);
        if (offsetInBytes > indexBuffer.SizeInBytes || offsetInBytes % stride != 0)
        {
            throw new ArgumentOutOfRangeException(nameof(offsetInBytes), SR.IndexOffsetInvalid);
        }
        if (indexCount > (indexBuffer.SizeInBytes - offsetInBytes) / stride)
        {
            throw new ArgumentOutOfRangeException(nameof(indexCount), SR.IndexWindowInvalid);
        }

        Handle = device.Backend.IndexArrayCreate(buffer, offsetInBytes, indexCount);
        IndexCount = indexCount;
    }

    public uint IndexCount { get; }
}

