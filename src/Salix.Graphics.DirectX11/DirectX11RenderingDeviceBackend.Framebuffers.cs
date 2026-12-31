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
    public FramebufferFormat FramebufferGetFormat(ResourceId framebuffer) => Get<DirectX11FramebufferResource>(framebuffer).Format;

    public ResourceId FramebufferCreate(ReadOnlySpan<ResourceId> textures, FramebufferFormat? formatOverride)
    {
        if (textures.IsEmpty)
        {
            throw new SalixBackendException(SR.FramebufferAttachmentRequired);
        }

        DirectX11TextureResource[] attachments = new DirectX11TextureResource[textures.Length];
        List<ResourceId> colorTextures = [];
        HashSet<ResourceId> seenTextures = [];
        var width = 0;
        var height = 0;
        var sampleCount = 0;
        var hasDepthAttachment = false;
        var hasStencil = false;

        for (int index = 0; index < textures.Length; index++)
        {
            ResourceId textureId = textures[index];
            DirectX11TextureResource texture = Get<DirectX11TextureResource>(textureId);
            attachments[index] = texture;

            if (!seenTextures.Add(textureId))
            {
                throw new SalixBackendException(SR.FramebufferDuplicateAttachment(textureId));
            }

            // The framebuffer model is a 2D render target; cubes, arrays, and volumes have no equivalent attachment here.
            if (texture.Format.Type != TextureType.Texture2D)
            {
                throw new SalixBackendException(SR.FramebufferAttachmentTypeUnsupported(texture.Format.Type));
            }

            if (texture.Format.Width <= 0 || texture.Format.Height <= 0)
            {
                throw new SalixBackendException(SR.FramebufferAttachmentSizeInvalid(
                    texture.Format.Width,
                    texture.Format.Height));
            }

            if (index == 0)
            {
                width = texture.Format.Width;
                height = texture.Format.Height;
                sampleCount = texture.SampleCount;
            }
            else
            {
                if (texture.Format.Width != width || texture.Format.Height != height)
                {
                    throw new SalixBackendException(SR.FramebufferAttachmentSizeMismatch(
                        width,
                        height,
                        texture.Format.Width,
                        texture.Format.Height));
                }

                if (texture.SampleCount != sampleCount)
                {
                    throw new SalixBackendException(SR.FramebufferAttachmentSampleCountMismatch(sampleCount, texture.SampleCount));
                }
            }

            if (DirectX11Conversions.IsDepthStencil(texture.Format.Format))
            {
                if (hasDepthAttachment)
                {
                    throw new SalixBackendException(SR.FramebufferMultipleDepthAttachments);
                }

                if ((texture.Format.Usage & TextureUsageBits.DepthStencilAttachment) == 0)
                {
                    throw new SalixBackendException(SR.FramebufferAttachmentUsageMismatch(textureId));
                }

                hasDepthAttachment = true;
                hasStencil = DirectX11Conversions.HasStencil(texture.Format.Format);
            }
            else
            {
                if ((texture.Format.Usage & TextureUsageBits.ColorAttachment) == 0)
                {
                    throw new SalixBackendException(SR.FramebufferAttachmentUsageMismatch(textureId));
                }

                colorTextures.Add(textureId);
            }
        }

        if (colorTextures.Count > Capabilities.MaximumColorAttachments)
        {
            throw new SalixBackendException(SR.FramebufferColorAttachmentLimitExceeded(colorTextures.Count));
        }

        FramebufferFormat format = GetFramebufferFormat(attachments, formatOverride);

        List<ComPtr<ID3D11RenderTargetView>> renderTargetViews = [];
        ComPtr<ID3D11DepthStencilView> depthStencilView = default;

        try
        {
            foreach (DirectX11TextureResource texture in attachments)
            {
                if (DirectX11Conversions.IsDepthStencil(texture.Format.Format))
                {
                    SilkMarshal.ThrowHResult(_device->CreateDepthStencilView(
                        texture.Resource.Handle,
                        null,
                        depthStencilView.GetAddressOf()));
                }
                else
                {
                    ComPtr<ID3D11RenderTargetView> renderTargetView = default;
                    SilkMarshal.ThrowHResult(_device->CreateRenderTargetView(
                        texture.Resource.Handle,
                        null,
                        renderTargetView.GetAddressOf()));

                    renderTargetViews.Add(renderTargetView);
                }
            }
        }
        catch
        {
            foreach (ComPtr<ID3D11RenderTargetView> renderTargetView in renderTargetViews)
            {
                renderTargetView.Dispose();
            }

            depthStencilView.Dispose();
            throw;
        }

        return _resources.Add(new DirectX11FramebufferResource
        {
            RenderTargetViews = [.. renderTargetViews],
            DepthStencilView = depthStencilView,
            ColorTextures = [.. colorTextures],
            Format = format,
            Width = width,
            Height = height,
            HasStencil = hasStencil
        });
    }

    public byte[] FramebufferReadColor(ResourceId framebuffer, int colorAttachmentIndex)
    {
        if (_activeDrawList is not null)
        {
            throw new InvalidOperationException(SR.FramebufferOperationWhileRecording);
        }

        DirectX11FramebufferResource resource = Get<DirectX11FramebufferResource>(framebuffer);
        DirectX11TextureResource texture = GetColorAttachment(resource, colorAttachmentIndex);

        if (texture.IsMultisampled)
        {
            throw new SalixBackendException(SR.ColorReadbackRequiresSingleSample(framebuffer));
        }

        if (!DirectX11Conversions.IsColorReadbackFormat(texture.Format.Format))
        {
            throw new SalixBackendException(SR.ColorReadbackFormatUnsupported(texture.Format.Format));
        }

        int width = texture.Format.Width;
        int height = texture.Format.Height;

        Texture2DDesc stagingDescription = new()
        {
            Width = (uint)width,
            Height = (uint)height,
            MipLevels = 1,
            ArraySize = 1,
            Format = DirectX11Conversions.ToDxgiFormat(texture.Format.Format),
            SampleDesc = new DxgiSampleDesc { Count = 1, Quality = 0 },
            Usage = Usage.Staging,
            BindFlags = 0,
            CPUAccessFlags = (uint)CpuAccessFlag.Read,
            MiscFlags = 0
        };

        ComPtr<ID3D11Texture2D> staging = default;
        SilkMarshal.ThrowHResult(_device->CreateTexture2D(&stagingDescription, null, staging.GetAddressOf()));

        try
        {
            // A resource that is still bound as a render target cannot be copied from, so unbind the views first.
            // Copying only subresource zero reads the attachment's base mip and layer even when the texture has more.
            _context->OMSetRenderTargets(0, null, null);
            _context->CopySubresourceRegion(
                (ID3D11Resource*)staging.Handle,
                0,
                0,
                0,
                0,
                texture.Resource.Handle,
                0,
                null);

            MappedSubresource mapped;
            SilkMarshal.ThrowHResult(_context->Map((ID3D11Resource*)staging.Handle, 0, Map.Read, 0, &mapped));

            try
            {
                byte[] pixels = new byte[width * height * 4];
                int rowLength = width * 4;
                bool isBgra = DirectX11Conversions.IsBgra(texture.Format.Format);

                for (int y = 0; y < height; y++)
                {
                    int rowOffset = y * rowLength;
                    Marshal.Copy((nint)mapped.PData + (y * (int)mapped.RowPitch), pixels, rowOffset, rowLength);

                    if (isBgra)
                    {
                        for (int x = 0; x < width; x++)
                        {
                            int pixelOffset = rowOffset + (x * 4);
                            (pixels[pixelOffset], pixels[pixelOffset + 2]) = (pixels[pixelOffset + 2], pixels[pixelOffset]);
                        }
                    }
                }

                return pixels;
            }
            finally
            {
                _context->Unmap((ID3D11Resource*)staging.Handle, 0);
            }
        }
        finally
        {
            staging.Dispose();
        }
    }

    public void FramebufferResolveColor(
        ResourceId source,
        int sourceColorAttachmentIndex,
        ResourceId destination,
        int destinationColorAttachmentIndex)
    {
        if (_activeDrawList is not null)
        {
            throw new InvalidOperationException(SR.FramebufferOperationWhileRecording);
        }

        DirectX11FramebufferResource sourceResource = Get<DirectX11FramebufferResource>(source);
        DirectX11FramebufferResource destinationResource = Get<DirectX11FramebufferResource>(destination);
        DirectX11TextureResource sourceTexture = GetColorAttachment(sourceResource, sourceColorAttachmentIndex);
        DirectX11TextureResource destinationTexture = GetColorAttachment(destinationResource, destinationColorAttachmentIndex);

        if (!sourceTexture.IsMultisampled)
        {
            throw new SalixBackendException(SR.ColorResolveRequiresMultisampledSource);
        }

        if (destinationTexture.IsMultisampled)
        {
            throw new SalixBackendException(SR.ColorResolveRequiresSingleSampledDestination);
        }

        if (sourceTexture.Format.Width != destinationTexture.Format.Width
            || sourceTexture.Format.Height != destinationTexture.Format.Height)
        {
            throw new SalixBackendException(SR.ColorResolveSizeMismatch(
                sourceTexture.Format.Width,
                sourceTexture.Format.Height,
                destinationTexture.Format.Width,
                destinationTexture.Format.Height));
        }

        if (!DirectX11Conversions.IsColorReadbackFormat(sourceTexture.Format.Format)
            || !DirectX11Conversions.IsColorReadbackFormat(destinationTexture.Format.Format))
        {
            throw new SalixBackendException(SR.ColorResolveFormatUnsupported(
                DirectX11Conversions.IsColorReadbackFormat(sourceTexture.Format.Format)
                    ? destinationTexture.Format.Format
                    : sourceTexture.Format.Format));
        }

        if (sourceTexture.Format.Format != destinationTexture.Format.Format)
        {
            throw new SalixBackendException(SR.ColorResolveFormatMismatch(
                sourceTexture.Format.Format,
                destinationTexture.Format.Format));
        }

        // Neither resource may be bound while Direct3D resolves the multisampled source into the destination.
        _context->OMSetRenderTargets(0, null, null);
        _context->ResolveSubresource(
            destinationTexture.Resource.Handle,
            0,
            sourceTexture.Resource.Handle,
            0,
            DirectX11Conversions.ToDxgiFormat(sourceTexture.Format.Format));
    }

    public ResourceId RenderPipelineCreate(
        ResourceId shaderProgram,
        FramebufferFormat framebufferFormat,
        VertexFormat vertexFormat,
        RenderPrimitive primitive,
        in PipelineRasterizationState rasterizationState,
        in PipelineMultisampleState multisampleState,
        in PipelineDepthStencilState depthStencilState,
        PipelineColorBlendState colorBlendState)
    {
        DirectX11ShaderProgramResource program = Get<DirectX11ShaderProgramResource>(shaderProgram);

        ReadOnlySpan<AttachmentFormat> framebufferAttachments = framebufferFormat.Attachments;
        int sampleCount = NormalizeSampleCount(multisampleState.SampleCount);
        int framebufferSampleCount = GetFormatSampleCount(framebufferAttachments);

        if (sampleCount != framebufferSampleCount)
        {
            throw new SalixBackendException(SR.PipelineSampleCountMismatch(sampleCount, framebufferSampleCount));
        }

        if (depthStencilState.EnableStencilTest && !HasStencilAttachment(framebufferAttachments))
        {
            throw new SalixBackendException(SR.PipelineStencilRequiresStencilAttachment);
        }

        ReadOnlySpan<VertexAttribute> attributes = vertexFormat.Attributes;
        byte[] vertexBytecode = program.VertexShaderBytecode;
        ComPtr<ID3D11VertexShader> pipelineVertexShader = default;
        ID3D11VertexShader* pipelineVertexShaderHandle = program.VertexShader.Handle;
        if (program.VertexSpirv.Length > 0)
        {
            // The vertex shader was stored as SPIR-V; compile it now that the vertex format supplies the semantics.
            vertexBytecode = CompileSpirvToBytecode(ShaderStage.Vertex, program.VertexSpirv, program.VertexEntryPoint, attributes);

            fixed (byte* bytecodePointer = vertexBytecode)
            {
                SilkMarshal.ThrowHResult(_device->CreateVertexShader(
                    bytecodePointer,
                    (nuint)vertexBytecode.Length,
                    null,
                    pipelineVertexShader.GetAddressOf()));
            }

            pipelineVertexShaderHandle = pipelineVertexShader.Handle;
        }

        ComPtr<ID3D11InputLayout> inputLayout = attributes.Length > 0
            ? CreateInputLayout(attributes, vertexBytecode)
            : default;

        RasterizerDesc rasterizerDescription = new()
        {
            FillMode = rasterizationState.Wireframe ? FillMode.Wireframe : FillMode.Solid,
            CullMode = DirectX11Conversions.ToCullMode(rasterizationState.CullMode),
            FrontCounterClockwise = rasterizationState.FrontFace == PolygonFrontFace.CounterClockwise,

            // Direct3D 11 has no depth clamp; disabling clipping keeps geometry outside the depth range instead of discarding it.
            DepthClipEnable = !rasterizationState.DepthClampEnabled,
            ScissorEnable = true,
            MultisampleEnable = sampleCount > 1,
            AntialiasedLineEnable = false
        };

        DepthStencilDesc depthStencilDescription = new()
        {
            DepthEnable = depthStencilState.EnableDepthTest,
            DepthWriteMask = depthStencilState.EnableDepthWrite ? DepthWriteMask.All : DepthWriteMask.Zero,
            DepthFunc = DirectX11Conversions.ToComparisonFunction(depthStencilState.DepthCompareOperator),
            StencilEnable = depthStencilState.EnableStencilTest,
            StencilReadMask = depthStencilState.StencilReadMask,
            StencilWriteMask = depthStencilState.StencilWriteMask,
            FrontFace = ToStencilFace(depthStencilState.FrontStencil),
            BackFace = ToStencilFace(depthStencilState.BackStencil)
        };

        BlendDesc blendDescription = new()
        {
            AlphaToCoverageEnable = false,
            IndependentBlendEnable = colorBlendState.Attachments.Length > 1
        };

        int blendAttachmentCount = Math.Min(colorBlendState.Attachments.Length, 8);
        for (int attachmentIndex = 0; attachmentIndex < Math.Max(1, blendAttachmentCount); attachmentIndex++)
        {
            PipelineColorBlendAttachment blend = blendAttachmentCount == 0
                ? new PipelineColorBlendAttachment()
                : colorBlendState.Attachments[attachmentIndex];
            blendDescription.RenderTarget[attachmentIndex] = new RenderTargetBlendDesc
            {
                BlendEnable = blend.EnableBlend,
                SrcBlend = DirectX11Conversions.ToBlend(blend.SourceColorBlendFactor),
                DestBlend = DirectX11Conversions.ToBlend(blend.DestinationColorBlendFactor),
                BlendOp = DirectX11Conversions.ToBlendOperation(blend.ColorBlendOperation),
                SrcBlendAlpha = DirectX11Conversions.ToBlend(blend.SourceAlphaBlendFactor),
                DestBlendAlpha = DirectX11Conversions.ToBlend(blend.DestinationAlphaBlendFactor),
                BlendOpAlpha = DirectX11Conversions.ToBlendOperation(blend.AlphaBlendOperation),
                RenderTargetWriteMask = (byte)ColorWriteEnable.All
            };
        }

        ComPtr<ID3D11RasterizerState> rasterizerState = default;
        SilkMarshal.ThrowHResult(_device->CreateRasterizerState(&rasterizerDescription, rasterizerState.GetAddressOf()));

        ComPtr<ID3D11DepthStencilState> depthStencilStateObject = default;
        SilkMarshal.ThrowHResult(_device->CreateDepthStencilState(&depthStencilDescription, depthStencilStateObject.GetAddressOf()));

        ComPtr<ID3D11BlendState> blendState = default;
        SilkMarshal.ThrowHResult(_device->CreateBlendState(&blendDescription, blendState.GetAddressOf()));

        return _resources.Add(new DirectX11RenderPipelineResource
        {
            Program = shaderProgram,
            FramebufferFormat = framebufferFormat,
            InputLayout = inputLayout,
            VertexShaderObject = pipelineVertexShader,
            VertexShader = pipelineVertexShaderHandle,
            PixelShader = program.PixelShader.Handle,
            RasterizerState = rasterizerState,
            DepthStencilState = depthStencilStateObject,
            BlendState = blendState,
            PrimitiveTopology = DirectX11Conversions.ToPrimitiveTopology(primitive)
        });
    }

    public void FreeResource(ResourceId resourceId) => _resources.Remove(resourceId).Destroy();
}
