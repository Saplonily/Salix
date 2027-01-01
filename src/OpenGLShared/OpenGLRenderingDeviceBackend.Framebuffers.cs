namespace Salix.Graphics.OpenGL;

internal sealed unsafe partial class OpenGLRenderingDeviceBackend
{
    public FramebufferFormat FramebufferGetFormat(ResourceId framebuffer) => Get<OpenGLFramebufferResource>(framebuffer).Format;

    public ResourceId FramebufferCreate(ReadOnlySpan<ResourceId> textures, FramebufferFormat? formatOverride)
    {
        if (textures.IsEmpty)
        {
            throw new SalixBackendException(SR.FramebufferAttachmentRequired);
        }

        OpenGLTextureResource[] attachedTextures = new OpenGLTextureResource[textures.Length];

        for (int index = 0; index < textures.Length; index++)
        {
            OpenGLTextureResource texture = Get<OpenGLTextureResource>(textures[index]);

            if (texture.Format.Type != TextureType.Texture2D)
            {
                throw new SalixBackendException(SR.FramebufferAttachmentType(index, texture.Format.Type));
            }

            if (texture.Format.ArrayLayers != 1 || texture.Format.Depth != 1)
            {
                throw new SalixBackendException(SR.FramebufferAttachmentLayer(index, texture.Format.ArrayLayers));
            }

            if (texture.Format.Width <= 0 || texture.Format.Height <= 0)
            {
                throw new SalixBackendException(SR.FramebufferAttachmentSize(index, texture.Format.Width, texture.Format.Height));
            }

            bool depthStencil = OpenGLConversions.IsDepthStencil(texture.Format.Format);
            TextureUsageBits requiredUsage = depthStencil ? TextureUsageBits.DepthStencilAttachment : TextureUsageBits.ColorAttachment;

            if ((texture.Format.Usage & requiredUsage) == 0)
            {
                throw new SalixBackendException(SR.FramebufferAttachmentUsage(
                    index, depthStencil ? "depth/stencil" : "color", requiredUsage));
            }

            for (int previous = 0; previous < index; previous++)
            {
                if (textures[previous] == textures[index])
                {
                    throw new SalixBackendException(SR.FramebufferDuplicateAttachment(textures[index]));
                }
            }

            attachedTextures[index] = texture;
        }

        int width = attachedTextures[0].Format.Width;
        int height = attachedTextures[0].Format.Height;
        int sampleCount = attachedTextures[0].SampleCount;
        var colorCount = 0;
        var depthCount = 0;

        for (int index = 0; index < attachedTextures.Length; index++)
        {
            OpenGLTextureResource texture = attachedTextures[index];

            if (texture.Format.Width != width || texture.Format.Height != height)
            {
                throw new SalixBackendException(
                    SR.FramebufferAttachmentSizeMismatch(index, texture.Format.Width, texture.Format.Height, width, height));
            }

            if (texture.SampleCount != sampleCount)
            {
                throw new SalixBackendException(SR.FramebufferAttachmentSamplesMismatch(index, texture.SampleCount, sampleCount));
            }

            if (OpenGLConversions.IsColorFormat(texture.Format.Format))
            {
                colorCount++;
            }
            else
            {
                depthCount++;
            }
        }

        if (depthCount > 1)
        {
            throw new SalixBackendException(SR.FramebufferDepthAttachmentLimit(depthCount));
        }

        if (colorCount > Capabilities.MaximumColorAttachments)
        {
            throw new SalixBackendException(SR.FramebufferColorAttachmentLimit(colorCount, Capabilities.MaximumColorAttachments));
        }

        FramebufferFormat format = GetFramebufferFormat(attachedTextures, formatOverride);

        var handle = 0u;
        _gl.GenFramebuffers(1, &handle);

        uint previousFramebuffer = _boundFramebuffer;
        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, handle);
        _boundFramebuffer = handle;

        ResourceId[] colorAttachmentIds = new ResourceId[colorCount];
        DrawBufferMode[] drawBuffers = new DrawBufferMode[colorCount];
        var colorIndex = 0;
        var srgb = false;

        for (int index = 0; index < attachedTextures.Length; index++)
        {
            OpenGLTextureResource texture = attachedTextures[index];

            FramebufferAttachment attachment;
            if (OpenGLConversions.IsDepthStencil(texture.Format.Format))
            {
                attachment = texture.Format.Format == DataFormat.Depth24Stencil8
                    ? FramebufferAttachment.DepthStencilAttachment
                    : FramebufferAttachment.DepthAttachment;
            }
            else
            {
                attachment = FramebufferAttachment.ColorAttachment0 + colorIndex;
                colorAttachmentIds[colorIndex] = textures[index];
                drawBuffers[colorIndex] = ToDrawBufferMode(colorIndex);
                srgb |= OpenGLConversions.IsSrgbFormat(texture.Format.Format);
                colorIndex++;
            }

            texture.Attach(_gl, attachment);
        }

        if (colorCount > 0)
        {
            _gl.DrawBuffers(drawBuffers);
        }
        else
        {
            // A depth-only framebuffer must select no color buffer; strict GL 3.3 drivers reject the default color attachment 0.
            _gl.DrawBuffers([DrawBufferMode.None]);
            _gl.ReadBuffer(ReadBufferMode.None);
        }

        GLEnum status = _gl.CheckFramebufferStatus(FramebufferTarget.Framebuffer);
        if (status != (GLEnum)FramebufferStatus.Complete)
        {
            _gl.BindFramebuffer(FramebufferTarget.Framebuffer, previousFramebuffer);
            _boundFramebuffer = previousFramebuffer;

            var incompleteHandle = handle;
            _gl.DeleteFramebuffers(1, &incompleteHandle);

            throw new SalixBackendException(SR.FramebufferIncomplete(((uint)status).ToString("X4")));
        }

        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, previousFramebuffer);
        _boundFramebuffer = previousFramebuffer;

        return _resources.Add(new OpenGLFramebufferResource
        {
            Handle = handle,
            Format = format,
            Width = width,
            Height = height,
            SampleCount = sampleCount,
            TopRowFirst = true,
            Srgb = srgb,
            ColorAttachmentIds = colorAttachmentIds,
            DrawBuffers = drawBuffers
        });
    }

    public byte[] CaptureBackbuffer(int width, int height)
        => ReadColor(_screen, width, height);

    public byte[] FramebufferReadColor(ResourceId framebuffer, int colorAttachmentIndex)
    {
        if (_activeDrawList is not null)
        {
            throw new InvalidOperationException(SR.FramebufferAccessWhileDrawListActive);
        }

        OpenGLFramebufferResource resource = Get<OpenGLFramebufferResource>(framebuffer);
        OpenGLTextureResource attachment = GetColorAttachment(resource, colorAttachmentIndex);

        if (attachment.IsMultisample)
        {
            throw new SalixBackendException(SR.FramebufferColorAttachmentNotSingleSampled);
        }

        if (!OpenGLConversions.IsColorReadbackFormat(attachment.Format.Format))
        {
            throw new SalixBackendException(SR.FramebufferColorAttachmentFormatUnsupported(attachment.Format.Format));
        }

        return ReadColor(resource, resource.Width, resource.Height, ToReadBufferMode(colorAttachmentIndex));
    }

    private byte[] ReadColor(OpenGLFramebufferResource target, int width, int height, ReadBufferMode? readBuffer = null)
    {
        byte[] pixels = new byte[width * height * 4];
        _gl.BindFramebuffer(FramebufferTarget.ReadFramebuffer, target.Handle);
        ReadBufferMode previousReadBuffer = default;
        if (readBuffer.HasValue)
        {
            previousReadBuffer = (ReadBufferMode)_gl.GetInteger(GLEnum.ReadBuffer);
            _gl.ReadBuffer(readBuffer.Value);
        }

        _gl.PixelStore(PixelStoreParameter.PackAlignment, 1);
        fixed (byte* pointer = pixels)
        {
            _gl.ReadPixels(0, 0, (uint)width, (uint)height, PixelFormat.Rgba, PixelType.UnsignedByte, pointer);
        }

        if (readBuffer.HasValue) _gl.ReadBuffer(previousReadBuffer);
        _gl.BindFramebuffer(FramebufferTarget.ReadFramebuffer, _boundFramebuffer);
        if (!target.TopRowFirst) FlipRows(pixels, width, height);
        return pixels;
    }

    public void FramebufferResolveColor(
        ResourceId source,
        int sourceColorAttachmentIndex,
        ResourceId destination,
        int destinationColorAttachmentIndex)
    {
        if (_activeDrawList is not null)
        {
            throw new InvalidOperationException(SR.FramebufferAccessWhileDrawListActive);
        }

        OpenGLFramebufferResource sourceFramebuffer = Get<OpenGLFramebufferResource>(source);
        OpenGLFramebufferResource destinationFramebuffer = Get<OpenGLFramebufferResource>(destination);
        OpenGLTextureResource sourceAttachment = GetColorAttachment(sourceFramebuffer, sourceColorAttachmentIndex);
        OpenGLTextureResource destinationAttachment = GetColorAttachment(destinationFramebuffer, destinationColorAttachmentIndex);

        if (sourceFramebuffer.Handle == destinationFramebuffer.Handle)
        {
            throw new SalixBackendException(SR.FramebufferResolveSameFramebuffer);
        }

        if (!sourceAttachment.IsMultisample)
        {
            throw new SalixBackendException(SR.FramebufferResolveSourceNotMultisampled);
        }

        if (destinationAttachment.IsMultisample)
        {
            throw new SalixBackendException(SR.FramebufferResolveDestinationMultisampled);
        }

        if (sourceFramebuffer.Width != destinationFramebuffer.Width || sourceFramebuffer.Height != destinationFramebuffer.Height)
        {
            throw new SalixBackendException(SR.FramebufferResolveSizeMismatch(
                sourceFramebuffer.Width, sourceFramebuffer.Height, destinationFramebuffer.Width, destinationFramebuffer.Height));
        }

        if (sourceAttachment.Format.Format != destinationAttachment.Format.Format)
        {
            throw new SalixBackendException(SR.FramebufferResolveFormatMismatch(
                sourceAttachment.Format.Format, destinationAttachment.Format.Format));
        }

        if (!OpenGLConversions.IsColorReadbackFormat(sourceAttachment.Format.Format))
        {
            throw new SalixBackendException(SR.FramebufferColorAttachmentFormatUnsupported(sourceAttachment.Format.Format));
        }

        ResolveColor(sourceFramebuffer, sourceColorAttachmentIndex, sourceAttachment, destinationFramebuffer, destinationColorAttachmentIndex);
    }

    private static FramebufferFormat GetFramebufferFormat(ReadOnlySpan<OpenGLTextureResource> textures, FramebufferFormat? formatOverride)
    {
        if (formatOverride is null)
        {
            Span<AttachmentFormat> formats = stackalloc AttachmentFormat[textures.Length];
            for (int index = 0; index < textures.Length; index++)
            {
                OpenGLTextureResource texture = textures[index];
                formats[index] = new AttachmentFormat(texture.Format.Format, (TextureSamples)texture.SampleCount);
            }

            return new FramebufferFormat(formats);
        }

        ReadOnlySpan<AttachmentFormat> declaredFormats = formatOverride.Attachments;
        if (declaredFormats.Length != textures.Length)
        {
            throw new SalixBackendException(
                SR.FramebufferFormatAttachmentCountMismatch(declaredFormats.Length, textures.Length));
        }

        for (int index = 0; index < declaredFormats.Length; index++)
        {
            AttachmentFormat declared = declaredFormats[index];
            OpenGLTextureResource actual = textures[index];

            if (declared.Format != actual.Format.Format)
            {
                throw new SalixBackendException(
                    SR.FramebufferFormatAttachmentMismatch(index, declared.Format, actual.Format.Format));
            }

            int declaredSamples = OpenGLConversions.GetSampleCount(declared.Samples);
            if (declaredSamples != actual.SampleCount)
            {
                throw new SalixBackendException(
                    SR.FramebufferFormatSamplesMismatch(index, declaredSamples, actual.SampleCount));
            }
        }

        return formatOverride;
    }

    private OpenGLTextureResource GetColorAttachment(OpenGLFramebufferResource framebuffer, int colorAttachmentIndex)
    {
        if ((uint)colorAttachmentIndex >= (uint)framebuffer.ColorAttachmentIds.Length)
        {
            throw new SalixBackendException(
                SR.FramebufferColorAttachmentIndexOutOfRange(colorAttachmentIndex, framebuffer.ColorAttachmentIds.Length));
        }

        return Get<OpenGLTextureResource>(framebuffer.ColorAttachmentIds[colorAttachmentIndex]);
    }

    private static ReadBufferMode ToReadBufferMode(int colorAttachmentIndex)
        => (ReadBufferMode)((int)ReadBufferMode.ColorAttachment0 + colorAttachmentIndex);

    private static DrawBufferMode ToDrawBufferMode(int colorAttachmentIndex)
        => (DrawBufferMode)((int)DrawBufferMode.ColorAttachment0 + colorAttachmentIndex);

    /// <summary>OpenGL image origin is bottom-left; the framework exposes images top-row-first.</summary>
    private static void FlipRows(byte[] pixels, int width, int height)
    {
        byte[] row = new byte[width * 4];

        for (int top = 0, bottom = height - 1; top < bottom; top++, bottom--)
        {
            int topOffset = top * width * 4;
            int bottomOffset = bottom * width * 4;

            System.Buffer.BlockCopy(pixels, topOffset, row, 0, row.Length);
            System.Buffer.BlockCopy(pixels, bottomOffset, pixels, topOffset, row.Length);
            System.Buffer.BlockCopy(row, 0, pixels, bottomOffset, row.Length);
        }
    }
}
