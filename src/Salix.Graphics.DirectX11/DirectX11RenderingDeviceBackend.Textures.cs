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
    public ResourceId TextureCreate(in TextureFormat format, ReadOnlySpan<byte> initialData)
    {
        DxgiFormat dxgiFormat = DirectX11Conversions.ToDxgiFormat(format.Format);
        int levelCount = Math.Max(1, format.Mipmaps);
        int layers = format.Type switch
        {
            TextureType.TextureCube => 6,
            TextureType.Texture2DArray => Math.Max(1, format.ArrayLayers),
            _ => 1
        };

        if (format.Type == TextureType.TextureCube && !initialData.IsEmpty &&
            initialData.Length < checked(6L * format.Width * format.Height * DirectX11Conversions.BytesPerPixel(format.Format)))
        {
            throw new SalixBackendException(SR.CubeInitialDataIncomplete);
        }

        bool shaderReadable = (format.Usage & TextureUsageBits.Sampling) != 0
            && !DirectX11Conversions.IsDepthStencil(format.Format);
        uint bindFlags = shaderReadable ? (uint)BindFlag.ShaderResource : 0;

        if ((format.Usage & TextureUsageBits.ColorAttachment) != 0)
        {
            bindFlags |= (uint)BindFlag.RenderTarget;
        }

        if ((format.Usage & TextureUsageBits.DepthStencilAttachment) != 0)
        {
            bindFlags |= (uint)BindFlag.DepthStencil;
        }

        if ((format.Usage & TextureUsageBits.Storage) != 0)
        {
            bindFlags |= (uint)BindFlag.UnorderedAccess;
        }

        int sampleCount = NormalizeSampleCount(format.Samples);

        if (sampleCount > 1)
        {
            ValidateMultisampledTexture(format, sampleCount, initialData);

            uint qualityLevels = 0;
            SilkMarshal.ThrowHResult(_device->CheckMultisampleQualityLevels(
                dxgiFormat,
                (uint)sampleCount,
                &qualityLevels));

            if (qualityLevels == 0)
            {
                throw new SalixBackendException(SR.MultisampleCountUnsupported(format.Format, sampleCount));
            }
        }

        ComPtr<ID3D11Resource> resource = default;
        ComPtr<ID3D11Texture2D> texture2D = default;
        ComPtr<ID3D11Texture3D> texture3D = default;

        fixed (byte* pointer = initialData)
        {
            switch (format.Type)
            {
            case TextureType.Texture3D:
            {
                Texture3DDesc description = new()
                {
                    Width = (uint)format.Width,
                    Height = (uint)format.Height,
                    Depth = (uint)Math.Max(1, format.Depth),
                    MipLevels = (uint)levelCount,
                    Format = dxgiFormat,
                    Usage = Usage.Default,
                    BindFlags = bindFlags,
                    CPUAccessFlags = (uint)CpuAccessFlag.None,
                    MiscFlags = 0
                };

                int result;

                if (initialData.IsEmpty)
                {
                    result = _device->CreateTexture3D(&description, null, texture3D.GetAddressOf());
                }
                else
                {
                    SubresourceData subresource = BuildVolumeSubresource(format, pointer);
                    result = _device->CreateTexture3D(&description, &subresource, texture3D.GetAddressOf());
                }

                SilkMarshal.ThrowHResult(result);
                resource.Handle = (ID3D11Resource*)texture3D.Detach();
                break;
            }

            default:
            {
                Texture2DDesc description = new()
                {
                    Width = (uint)format.Width,
                    Height = (uint)format.Height,
                    MipLevels = (uint)levelCount,
                    ArraySize = (uint)layers,
                    Format = dxgiFormat,
                    SampleDesc = new DxgiSampleDesc { Count = (uint)sampleCount, Quality = 0 },
                    Usage = Usage.Default,
                    BindFlags = bindFlags,
                    CPUAccessFlags = (uint)CpuAccessFlag.None,
                    MiscFlags = format.Type == TextureType.TextureCube
                        ? (uint)ResourceMiscFlag.Texturecube
                        : 0
                };

                int result;

                if (initialData.IsEmpty)
                {
                    result = _device->CreateTexture2D(&description, null, texture2D.GetAddressOf());
                }
                else
                {
                    SubresourceData[] subresources = BuildSurfaceSubresources(format, pointer);

                    fixed (SubresourceData* subresourcePointer = subresources)
                    {
                        result = _device->CreateTexture2D(&description, subresourcePointer, texture2D.GetAddressOf());
                    }
                }

                // A texture that is only sampled and updated needs no shader resource view until the draw and no
                // render target, but a fully specified initial subresource set is still required for default usage.
                SilkMarshal.ThrowHResult(result);
                resource.Handle = (ID3D11Resource*)texture2D.Detach();
                break;
            }
            }
        }

        ComPtr<ID3D11ShaderResourceView> shaderResourceView = default;

        if (shaderReadable)
        {
            shaderResourceView = CreateShaderResourceView(resource.Handle, format);
        }

        return _resources.Add(new DirectX11TextureResource
        {
            Resource = resource,
            ShaderResourceView = shaderResourceView,
            Format = format,
            MipLevels = levelCount,
            ArrayLayers = layers,
            SampleCount = sampleCount
        });
    }

    public void TextureUpdate(ResourceId texture, uint layer, uint mipmap, ReadOnlySpan<byte> data)
    {
        DirectX11TextureResource resource = Get<DirectX11TextureResource>(texture);

        if (resource.IsMultisampled)
        {
            throw new SalixBackendException(SR.MultisampledTextureCannotBeUpdated(texture));
        }

        TextureFormat format = resource.Format;
        int level = (int)mipmap;
        int width = Math.Max(1, format.Width >> level);
        int height = Math.Max(1, format.Height >> level);
        uint bytesPerPixel = DirectX11Conversions.BytesPerPixel(format.Format);
        uint rowPitch = (uint)width * bytesPerPixel;
        uint depthPitch = rowPitch * (uint)height;

        uint subresource = format.Type == TextureType.Texture3D
            ? (uint)level
            : (uint)level + (layer * (uint)resource.MipLevels);

        fixed (byte* pointer = data)
        {
            _context->UpdateSubresource(resource.Resource.Handle, subresource, null, pointer, rowPitch, depthPitch);
        }
    }

    private ComPtr<ID3D11ShaderResourceView> CreateShaderResourceView(ID3D11Resource* resource, in TextureFormat format)
    {
        ComPtr<ID3D11ShaderResourceView> shaderResourceView = default;

        switch (format.Type)
        {
        case TextureType.TextureCube:
        {
            ShaderResourceViewDesc description = new()
            {
                Format = DirectX11Conversions.ToDxgiFormat(format.Format),
                ViewDimension = D3DSrvDimension.D3DSrvDimensionTexturecube
            };

            description.TextureCube.MipLevels = (uint)Math.Max(1, format.Mipmaps);

            SilkMarshal.ThrowHResult(_device->CreateShaderResourceView(
                resource,
                &description,
                shaderResourceView.GetAddressOf()));

            break;
        }

        case TextureType.Texture2DArray:
        {
            ShaderResourceViewDesc description = new()
            {
                Format = DirectX11Conversions.ToDxgiFormat(format.Format),
                ViewDimension = D3DSrvDimension.D3DSrvDimensionTexture2Darray
            };

            description.Texture2DArray.MipLevels = (uint)Math.Max(1, format.Mipmaps);
            description.Texture2DArray.ArraySize = (uint)Math.Max(1, format.ArrayLayers);

            SilkMarshal.ThrowHResult(_device->CreateShaderResourceView(
                resource,
                &description,
                shaderResourceView.GetAddressOf()));

            break;
        }

        default:
            SilkMarshal.ThrowHResult(_device->CreateShaderResourceView(
                resource,
                null,
                shaderResourceView.GetAddressOf()));
            break;
        }

        return shaderResourceView;
    }

    private static SubresourceData[] BuildSurfaceSubresources(in TextureFormat format, byte* pointer)
    {
        uint rowPitch = (uint)format.Width * DirectX11Conversions.BytesPerPixel(format.Format);
        uint slicePitch = rowPitch * (uint)format.Height;
        int levelCount = Math.Max(1, format.Mipmaps);
        int layers = format.Type == TextureType.TextureCube ? 6 : Math.Max(1, format.ArrayLayers);

        // Direct3D requires initial data for every subresource. Use the base level of each slice as backing
        // data for its coarser levels; callers supply their intended contents through TextureUpdate.
        SubresourceData[] subresources = new SubresourceData[levelCount * layers];

        for (int layer = 0; layer < layers; layer++)
        {
            for (int level = 0; level < levelCount; level++)
            {
                subresources[(layer * levelCount) + level] = new SubresourceData
                {
                    PSysMem = pointer + (layer * slicePitch),
                    SysMemPitch = rowPitch,
                    SysMemSlicePitch = slicePitch
                };
            }
        }

        return subresources;
    }

    private static SubresourceData BuildVolumeSubresource(in TextureFormat format, byte* pointer)
    {
        uint rowPitch = (uint)format.Width * DirectX11Conversions.BytesPerPixel(format.Format);
        uint slicePitch = rowPitch * (uint)format.Height;

        return new SubresourceData { PSysMem = pointer, SysMemPitch = rowPitch, SysMemSlicePitch = slicePitch };
    }

    /// <summary>Builds the input layout of a vertex format against the vertex shader bytecode that consumes it.</summary>
}
