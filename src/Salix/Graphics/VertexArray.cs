namespace Salix;

/// <summary>Binds a vertex layout to one or more vertex buffers.</summary>
public sealed class VertexArray : GraphicsResource
{
    public VertexArray(RenderingDevice device, uint vertexCount, VertexFormat format,
        ReadOnlySpan<VertexBuffer> vertexBuffers, ReadOnlySpan<ulong> offsets = default)
        : base(device)
    {
        ArgumentNullException.ThrowIfNull(format);
        Handle = device.Backend.VertexArrayCreate(vertexCount, format, device.HandlesOf(vertexBuffers), offsets);
        VertexCount = vertexCount;
        Format = format;
    }

    public uint VertexCount { get; }
    public VertexFormat Format { get; }
}
