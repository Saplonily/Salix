using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Silk.NET.OpenGL;
using GLUniformType = Silk.NET.OpenGL.UniformType;

namespace Salix.Graphics.OpenGL33;

internal sealed unsafe partial class OpenGL33RenderingDeviceBackend : IRenderingDeviceBackend, IDisposable
{
    public ResourceId VertexBufferCreate(uint sizeInBytes, ReadOnlySpan<byte> data, bool isDynamic)
        => CreateBuffer(BufferTargetARB.ArrayBuffer, sizeInBytes, data, isDynamic, IndexBufferFormat.UInt32);

    // Allocate and update index storage without touching the element-buffer binding of any VAO.
    public ResourceId IndexBufferCreate(uint sizeInBytes, IndexBufferFormat format, ReadOnlySpan<byte> data, bool isDynamic)
        => CreateBuffer(BufferTargetARB.CopyWriteBuffer, sizeInBytes, data, isDynamic, format);

    public ResourceId UniformBufferCreate(uint sizeInBytes, ReadOnlySpan<byte> data)
        => CreateBuffer(BufferTargetARB.UniformBuffer, sizeInBytes, data, false, IndexBufferFormat.UInt32);

    public void BufferUpdate(ResourceId buffer, uint offsetInBytes, ReadOnlySpan<byte> data)
    {
        OpenGLBufferResource resource = Get<OpenGLBufferResource>(buffer);
        _gl.BindBuffer(resource.Target, resource.Handle);

        fixed (byte* pointer = data)
        {
            _gl.BufferSubData((GLEnum)resource.Target, (nint)offsetInBytes, (nuint)data.Length, pointer);
        }
    }

    public ResourceId VertexArrayCreate(uint vertexCount, VertexFormat vertexFormat, ReadOnlySpan<ResourceId> vertexBuffers, ReadOnlySpan<ulong> offsets)
    {
        var handle = 0u;
        _gl.GenVertexArrays(1, &handle);
        _gl.BindVertexArray(handle);
        _boundVertexArray = handle;

        foreach (VertexAttribute attribute in vertexFormat.Attributes)
        {
            int bufferIndex = attribute.Frequency == VertexFrequency.Instance ? 1 : 0;

            if (bufferIndex >= vertexBuffers.Length)
            {
                throw new SalixBackendException(SR.InstanceBufferRequired);
            }

            OpenGLBufferResource buffer = Get<OpenGLBufferResource>(vertexBuffers[bufferIndex]);
            OpenGLFormatDescription description = OpenGLConversions.GetFormat(attribute.Format);
            ulong baseOffset = bufferIndex < offsets.Length ? offsets[bufferIndex] : 0;

            _gl.BindBuffer(BufferTargetARB.ArrayBuffer, buffer.Handle);
            _gl.EnableVertexAttribArray(attribute.Location);
            _gl.VertexAttribPointer(
                attribute.Location,
                description.ComponentCount,
                (GLEnum)description.PixelType,
                description.Normalized,
                attribute.StrideInBytes,
                (void*)(baseOffset + attribute.OffsetInBytes));

            if (attribute.Frequency == VertexFrequency.Instance)
            {
                _gl.VertexAttribDivisor(attribute.Location, 1);
            }
        }

        _gl.BindVertexArray(0);
        _boundVertexArray = 0;

        return _resources.Add(new OpenGLVertexArrayResource { Handle = handle, VertexCount = vertexCount });
    }

    public ResourceId IndexArrayCreate(ResourceId indexBuffer, uint offsetInBytes, uint indexCount)
    {
        OpenGLBufferResource buffer = Get<OpenGLBufferResource>(indexBuffer);

        return _resources.Add(new OpenGLIndexArrayResource
        {
            Handle = buffer.Handle,
            Count = indexCount,
            OffsetInBytes = offsetInBytes,
            Type = OpenGLConversions.ToIndexType(buffer.IndexFormat)
        });
    }

    private ResourceId CreateBuffer(
        BufferTargetARB target,
        uint sizeInBytes,
        ReadOnlySpan<byte> data,
        bool isDynamic,
        IndexBufferFormat indexFormat)
    {
        var handle = 0u;
        _gl.GenBuffers(1, &handle);
        _gl.BindBuffer(target, handle);

        fixed (byte* pointer = data)
        {
            _gl.BufferData(
                (GLEnum)target,
                (nuint)sizeInBytes,
                pointer,
                (GLEnum)(isDynamic ? BufferUsageARB.DynamicDraw : BufferUsageARB.StaticDraw));
        }

        return _resources.Add(new OpenGLBufferResource
        {
            Handle = handle,
            Target = target,
            SizeInBytes = sizeInBytes,
            IndexFormat = indexFormat
        });
    }

}
