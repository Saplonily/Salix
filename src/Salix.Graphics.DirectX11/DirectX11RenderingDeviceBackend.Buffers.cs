using System.Runtime.InteropServices;
using System.Text;
using Silk.NET.Core.Native;
using Silk.NET.Direct3D.Compilers;
using Silk.NET.Direct3D11;
using Silk.NET.Maths;
using DxgiFormat = Silk.NET.DXGI.Format;
using DxgiSampleDesc = Silk.NET.DXGI.SampleDesc;

namespace Salix.Graphics.DirectX11;

internal sealed unsafe partial class DirectX11RenderingDeviceBackend : IRenderingDeviceBackend, IDisposable
{
    public ResourceId VertexBufferCreate(uint sizeInBytes, ReadOnlySpan<byte> data, bool isDynamic)
        => CreateBuffer(sizeInBytes, data, (uint)BindFlag.VertexBuffer, IndexBufferFormat.UInt32);

    public ResourceId IndexBufferCreate(uint sizeInBytes, IndexBufferFormat format, ReadOnlySpan<byte> data, bool isDynamic)
        => CreateBuffer(sizeInBytes, data, (uint)BindFlag.IndexBuffer, format);

    public ResourceId UniformBufferCreate(uint sizeInBytes, ReadOnlySpan<byte> data)
    {
        // Constant buffers must occupy whole 16-byte registers, so a smaller request is padded up to the next multiple.
        uint alignedSize = (sizeInBytes + 15u) & ~15u;

        byte[] contents = new byte[alignedSize];
        data.CopyTo(contents);
        return CreateBuffer(alignedSize, contents, (uint)BindFlag.ConstantBuffer, IndexBufferFormat.UInt32, contents);
    }

    public void BufferUpdate(ResourceId buffer, uint offsetInBytes, ReadOnlySpan<byte> data)
    {
        DirectX11BufferResource resource = Get<DirectX11BufferResource>(buffer);
        if (data.IsEmpty)
        {
            return;
        }

        // D3D11 requires whole constant-buffer writes, so retain unchanged bytes in CPU storage.
        if (resource.ConstantBufferContents is { } contents)
        {
            data.CopyTo(contents.AsSpan((int)offsetInBytes));
            fixed (byte* pointer = contents)
            {
                _context->UpdateSubresource((ID3D11Resource*)resource.Buffer.Handle, 0, null, pointer, 0, 0);
            }
        }
        else
        {
            Box range = new() { Left = offsetInBytes, Right = offsetInBytes + (uint)data.Length, Bottom = 1, Back = 1 };
            fixed (byte* pointer = data)
            {
                _context->UpdateSubresource((ID3D11Resource*)resource.Buffer.Handle, 0, &range, pointer, 0, 0);
            }
        }
    }

    public ResourceId VertexArrayCreate(uint vertexCount, VertexFormat vertexFormat, ReadOnlySpan<ResourceId> vertexBuffers, ReadOnlySpan<ulong> offsets)
    {
        uint vertexStride = 0;
        uint instanceStride = 0;
        bool usesInstancing = false;

        foreach (VertexAttribute attribute in vertexFormat.Attributes)
        {
            if (attribute.Frequency == VertexFrequency.Instance)
            {
                usesInstancing = true;
                instanceStride = Math.Max(instanceStride, attribute.StrideInBytes);
            }
            else
            {
                vertexStride = Math.Max(vertexStride, attribute.StrideInBytes);
            }
        }

        if (usesInstancing && vertexBuffers.Length < 2)
        {
            throw new SalixBackendException(SR.InstanceBufferRequired);
        }

        int slotCount = usesInstancing ? 2 : 1;
        ID3D11Buffer*[] buffers = new ID3D11Buffer*[slotCount];
        uint[] strides = new uint[slotCount];
        uint[] bufferOffsets = new uint[slotCount];

        for (int slot = 0; slot < slotCount; slot++)
        {
            buffers[slot] = Get<DirectX11BufferResource>(vertexBuffers[slot]).Buffer.Handle;
            strides[slot] = slot == 0 ? vertexStride : instanceStride;
            bufferOffsets[slot] = slot < offsets.Length ? (uint)offsets[slot] : 0;
        }

        return _resources.Add(new DirectX11VertexArrayResource
        {
            Buffers = buffers,
            Strides = strides,
            Offsets = bufferOffsets,
            VertexCount = vertexCount
        });
    }

    public ResourceId IndexArrayCreate(ResourceId indexBuffer, uint offsetInBytes, uint indexCount)
    {
        DirectX11BufferResource buffer = Get<DirectX11BufferResource>(indexBuffer);

        return _resources.Add(new DirectX11IndexArrayResource
        {
            Buffer = buffer.Buffer.Handle,
            Format = DirectX11Conversions.ToIndexFormat(buffer.IndexFormat),
            OffsetInBytes = offsetInBytes,
            Count = indexCount
        });
    }

    private ResourceId CreateBuffer(uint sizeInBytes, ReadOnlySpan<byte> data, uint bindFlags, IndexBufferFormat indexFormat,
        byte[]? constantBufferContents = null)
    {
        BufferDesc description = new()
        {
            ByteWidth = sizeInBytes,
            Usage = Usage.Default,
            BindFlags = bindFlags,
            CPUAccessFlags = (uint)CpuAccessFlag.None,
            MiscFlags = 0,
            StructureByteStride = 0
        };

        ComPtr<ID3D11Buffer> buffer = default;

        fixed (byte* pointer = data)
        {
            SubresourceData initialData = new() { PSysMem = pointer, SysMemPitch = 0, SysMemSlicePitch = 0 };

            int result = data.IsEmpty
                ? _device->CreateBuffer(&description, null, buffer.GetAddressOf())
                : _device->CreateBuffer(&description, &initialData, buffer.GetAddressOf());

            SilkMarshal.ThrowHResult(result);
        }

        return _resources.Add(new DirectX11BufferResource
        {
            Buffer = buffer,
            SizeInBytes = sizeInBytes,
            IndexFormat = indexFormat,
            ConstantBufferContents = constantBufferContents
        });
    }

}
