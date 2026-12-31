namespace Salix.Graphics.Dummy;

/// <summary>
/// Virtual rendering device for headless runs and tests. Every <c>Create*</c> call returns a generational
/// <see cref="ResourceId"/> with the same lifetime contract as the real backends — using a released handle or
/// releasing one twice throws <see cref="InvalidOperationException"/> — while draws, clears, and presentation are
/// no-ops and no GPU or window is touched. Readback returns zero-filled buffers sized from the requested extent.
/// </summary>
internal sealed class DummyRenderingDeviceBackend : IRenderingDeviceBackend, IDisposable
{
    private readonly DummyResourceTable<DummyResource> _resources = new();

    private int _screenWidth;
    private int _screenHeight;

    private long _nextDrawListId = 1;
    private DrawListState? _activeDrawList;

    public DummyRenderingDeviceBackend(int screenWidth, int screenHeight, bool useSrgbBackbuffer)
    {
        _screenWidth = screenWidth;
        _screenHeight = screenHeight;
        ScreenFormat = new FramebufferFormat(
            new AttachmentFormat(useSrgbBackbuffer ? DataFormat.R8G8B8A8Srgb : DataFormat.R8G8B8A8Unorm),
            new AttachmentFormat(DataFormat.Depth24Stencil8));
    }

    public string BackendName => "Dummy";

    public GraphicsCapabilities Capabilities { get; } = new(
        maximumTexture2DSize: 16384, maximumTexture3DSize: 2048, maximumTextureCubeSize: 16384,
        maximumTextureArrayLayers: 2048, maximumColorAttachments: 8, maximumVertexAttributes: 16,
        maximumUniformBufferSize: 65536, maximumFragmentTextureUnits: 16, maximumAnisotropy: 16,
        supportsWireframe: true, supportsDepthClamp: true, supportsIndependentBlend: true, supportsClampToBorder: true);

    public FramebufferFormat ScreenFormat { get; }

    /// <summary>Updates the default framebuffer size baseline when the client area changes.</summary>
    public void SetScreenSize(int width, int height)
    {
        _screenWidth = width;
        _screenHeight = height;
    }

    // --- Textures ---

    public TextureSupport GetTextureSupport(in TextureFormat format)
    {
        if ((format.Usage & TextureUsageBits.Storage) != 0) return default;
        if (format.Format is DataFormat.Depth24Stencil8 or DataFormat.Depth32Float
            && format.Usage != TextureUsageBits.DepthStencilAttachment) return default;

        bool color = (format.Usage & TextureUsageBits.ColorAttachment) != 0;
        bool rgba8 = format.Format is DataFormat.R8G8B8A8Unorm or DataFormat.R8G8B8A8Srgb
            or DataFormat.B8G8R8A8Unorm or DataFormat.B8G8R8A8Srgb;
        bool multisampled = format.Samples > TextureSamples.Samples1;
        return new TextureSupport(
            canFilterLinearly: (format.Usage & TextureUsageBits.Sampling) != 0,
            canBlend: color,
            canReadColor: color && rgba8 && !multisampled,
            canResolveColor: color && rgba8 && multisampled);
    }

    public ResourceId TextureCreate(in TextureFormat format, ReadOnlySpan<byte> initialData)
        => _resources.Add(new DummyTextureResource { Format = format });

    public void TextureUpdate(ResourceId texture, uint layer, uint mipmap, ReadOnlySpan<byte> data)
        => Get<DummyTextureResource>(texture);

    // --- Buffers and vertex/index arrays ---

    public ResourceId VertexBufferCreate(uint sizeInBytes, ReadOnlySpan<byte> data, bool isDynamic)
        => _resources.Add(new DummyBufferResource());

    public ResourceId IndexBufferCreate(uint sizeInBytes, IndexBufferFormat format, ReadOnlySpan<byte> data, bool isDynamic)
        => _resources.Add(new DummyBufferResource());

    public ResourceId UniformBufferCreate(uint sizeInBytes, ReadOnlySpan<byte> data)
        => _resources.Add(new DummyBufferResource());

    public void BufferUpdate(ResourceId buffer, uint offsetInBytes, ReadOnlySpan<byte> data)
        => Get<DummyBufferResource>(buffer);

    public ResourceId VertexArrayCreate(uint vertexCount, VertexFormat vertexFormat, ReadOnlySpan<ResourceId> vertexBuffers, ReadOnlySpan<ulong> offsets)
    {
        foreach (ResourceId vertexBuffer in vertexBuffers)
        {
            Get<DummyBufferResource>(vertexBuffer);
        }

        return _resources.Add(new DummyVertexArrayResource { VertexCount = vertexCount });
    }

    public ResourceId IndexArrayCreate(ResourceId indexBuffer, uint offsetInBytes, uint indexCount)
    {
        Get<DummyBufferResource>(indexBuffer);
        return _resources.Add(new DummyIndexArrayResource { Count = indexCount });
    }

    // --- Samplers, shaders, and uniform sets ---

    public ResourceId SamplerCreate(in SamplerState state)
        => _resources.Add(new DummySamplerResource());

    public ResourceId ShaderCreateFromSpirv(ShaderStage stage, ReadOnlySpan<byte> spirv, string entryPoint)
        => _resources.Add(new DummyShaderResource { Stage = stage });

    public ResourceId ShaderProgramCreate(ResourceId vertexShader, ResourceId fragmentShader)
    {
        if (Get<DummyShaderResource>(vertexShader).Stage != ShaderStage.Vertex ||
            Get<DummyShaderResource>(fragmentShader).Stage != ShaderStage.Fragment)
        {
            throw new SalixBackendException(SR.ShaderStageMismatch);
        }
        return _resources.Add(new DummyShaderProgramResource());
    }

    public ResourceId UniformSetCreate(ReadOnlySpan<BackendUniform> uniforms, ResourceId shaderProgram, uint setIndex)
    {
        Get<DummyShaderProgramResource>(shaderProgram);
        return _resources.Add(new DummyUniformSetResource { SetIndex = setIndex });
    }

    // --- Framebuffers and render pipelines ---

    public FramebufferFormat FramebufferGetFormat(ResourceId framebuffer)
        => Get<DummyFramebufferResource>(framebuffer).Format;

    public ResourceId FramebufferCreate(ReadOnlySpan<ResourceId> textures, FramebufferFormat? formatOverride)
    {
        if (textures.IsEmpty)
        {
            throw new InvalidOperationException(SR.FramebufferAttachmentRequired);
        }

        if (formatOverride is not null && formatOverride.Attachments.Length != textures.Length)
        {
            throw new SalixBackendException(SR.FramebufferFormatOverrideMismatch);
        }

        AttachmentFormat[] formats = new AttachmentFormat[textures.Length];
        List<ResourceId> colorAttachmentIds = [];
        int width = 0;
        int height = 0;
        for (int index = 0; index < textures.Length; index++)
        {
            TextureFormat texture = Get<DummyTextureResource>(textures[index]).Format;
            TextureSamples samples = NormalizeSamples(texture.Samples);
            if (index == 0)
            {
                width = texture.Width;
                height = texture.Height;
            }
            else if (texture.Width != width || texture.Height != height)
            {
                throw new InvalidOperationException(SR.FramebufferAttachmentSizeMismatch(
                    index, texture.Width, texture.Height, width, height));
            }
            else if (samples != formats[0].Samples)
            {
                throw new SalixBackendException(SR.FramebufferFormatSampleCountMismatch);
            }

            formats[index] = new AttachmentFormat(texture.Format, samples);
            if (formatOverride is not null)
            {
                AttachmentFormat declared = formatOverride.Attachments[index];
                if (declared.Format != texture.Format || NormalizeSamples(declared.Samples) != samples)
                {
                    throw new SalixBackendException(SR.FramebufferFormatOverrideMismatch);
                }
            }

            if (texture.Format is not (DataFormat.Depth24Stencil8 or DataFormat.Depth32Float))
            {
                colorAttachmentIds.Add(textures[index]);
            }
        }

        return _resources.Add(new DummyFramebufferResource
        {
            Format = formatOverride ?? new FramebufferFormat(formats),
            Width = width,
            Height = height,
            ColorAttachmentIds = [.. colorAttachmentIds]
        });
    }

    public byte[] FramebufferReadColor(ResourceId framebuffer, int colorAttachmentIndex)
    {
        EnsureNoActiveDrawList();
        DummyFramebufferResource resource = Get<DummyFramebufferResource>(framebuffer);
        GetColorAttachment(resource, colorAttachmentIndex);
        return new byte[checked(resource.Width * resource.Height * 4)];
    }

    public void FramebufferResolveColor(ResourceId source, int sourceColorAttachmentIndex, ResourceId destination, int destinationColorAttachmentIndex)
    {
        EnsureNoActiveDrawList();
        DummyFramebufferResource sourceResource = Get<DummyFramebufferResource>(source);
        DummyFramebufferResource destinationResource = Get<DummyFramebufferResource>(destination);
        GetColorAttachment(sourceResource, sourceColorAttachmentIndex);
        GetColorAttachment(destinationResource, destinationColorAttachmentIndex);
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
        Get<DummyShaderProgramResource>(shaderProgram);

        ReadOnlySpan<AttachmentFormat> attachments = framebufferFormat.Attachments;
        TextureSamples targetSamples = NormalizeSamples(attachments[0].Samples);
        bool hasStencil = false;
        foreach (AttachmentFormat attachment in attachments)
        {
            if (NormalizeSamples(attachment.Samples) != targetSamples)
            {
                throw new SalixBackendException(SR.FramebufferFormatSampleCountMismatch);
            }

            hasStencil |= attachment.Format == DataFormat.Depth24Stencil8;
        }

        TextureSamples pipelineSamples = NormalizeSamples(multisampleState.SampleCount);
        if (pipelineSamples != targetSamples)
        {
            throw new SalixBackendException(SR.PipelineSampleCountMismatch((int)pipelineSamples, (int)targetSamples));
        }

        if (depthStencilState.EnableStencilTest && !hasStencil)
        {
            throw new SalixBackendException(SR.PipelineStencilRequiresStencilAttachment);
        }

        return _resources.Add(new DummyRenderPipelineResource { FramebufferFormat = framebufferFormat });
    }

    // --- Resource release ---

    public void FreeResource(ResourceId resourceId) => _resources.Remove(resourceId);

    // --- DrawList recording ---

    public long DrawListBeginForScreen(int screenIndex, ClearColor? clearColor, float clearDepth, uint clearStencil)
        => BeginDrawList(_screenWidth, _screenHeight, ScreenFormat);

    public long DrawListBegin(
        ResourceId framebuffer,
        InitialAction initialColorAction,
        FinalAction finalColorAction,
        InitialAction initialDepthAction,
        FinalAction finalDepthAction,
        ReadOnlySpan<ClearColor> clearColors,
        float clearDepth,
        uint clearStencil)
    {
        DummyFramebufferResource resource = Get<DummyFramebufferResource>(framebuffer);
        return BeginDrawList(resource.Width, resource.Height, resource.Format);
    }

    public void DrawListBindRenderPipeline(long drawListId, ResourceId renderPipeline)
    {
        DrawListState drawList = GetDrawList(drawListId);
        DummyRenderPipelineResource pipeline = Get<DummyRenderPipelineResource>(renderPipeline);

        if (pipeline.FramebufferFormat != drawList.FramebufferFormat)
        {
            throw new InvalidOperationException(
                SR.PipelineFramebufferFormatMismatch(pipeline.FramebufferFormat, drawList.FramebufferFormat));
        }

        drawList.Pipeline = renderPipeline;
    }

    public void DrawListBindVertexArray(long drawListId, ResourceId vertexArray)
    {
        DrawListState drawList = GetDrawList(drawListId);
        Get<DummyVertexArrayResource>(vertexArray);
        drawList.VertexArray = vertexArray;
    }

    public void DrawListBindIndexArray(long drawListId, ResourceId indexArray)
    {
        DrawListState drawList = GetDrawList(drawListId);
        Get<DummyIndexArrayResource>(indexArray);
        drawList.IndexArray = indexArray;
    }

    public void DrawListBindUniformSet(long drawListId, ResourceId uniformSet, uint setIndex)
    {
        DrawListState drawList = GetDrawList(drawListId);
        DummyUniformSetResource resource = Get<DummyUniformSetResource>(uniformSet);

        if (resource.SetIndex != setIndex)
        {
            throw new InvalidOperationException(SR.UniformSetIndexMismatch(resource.SetIndex, setIndex));
        }

        drawList.UniformSets[setIndex] = uniformSet;
    }

    public void DrawListSetViewport(long drawListId, float x, float y, float width, float height)
        => GetDrawList(drawListId);

    public void DrawListSetScissor(long drawListId, int x, int y, int width, int height)
        => GetDrawList(drawListId);

    public void DrawListSetStencilReference(long drawListId, byte reference)
    {
        DrawListState drawList = GetDrawList(drawListId);
        drawList.StencilReference = reference;
    }

    public void DrawListDraw(long drawListId, uint instances, uint proceduralVertexCount)
    {
        DrawListState drawList = PrepareDraw(drawListId);
        if (proceduralVertexCount == 0)
        {
            Get<DummyVertexArrayResource>(drawList.VertexArray);
        }
    }

    public void DrawListDrawIndexed(long drawListId, uint indexCount, uint firstIndex, uint instances)
    {
        DrawListState drawList = PrepareDraw(drawListId);
        if (!drawList.IndexArray.IsValid)
        {
            throw new InvalidOperationException(SR.IndexArrayRequired);
        }

        DummyIndexArrayResource indexArray = Get<DummyIndexArrayResource>(drawList.IndexArray);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(firstIndex, indexArray.Count);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(indexCount, indexArray.Count - firstIndex);
    }

    private DrawListState PrepareDraw(long drawListId)
    {
        DrawListState drawList = GetDrawList(drawListId);
        Get<DummyRenderPipelineResource>(drawList.Pipeline);
        return drawList;
    }

    public void DrawListEnd() => _activeDrawList = null;

    public byte[] CaptureBackbuffer(int width, int height)
        => new byte[checked(width * height * 4)];

    public void Dispose() => _activeDrawList = null;

    private long BeginDrawList(int width, int height, FramebufferFormat framebufferFormat)
    {
        if (_activeDrawList is not null)
        {
            throw new InvalidOperationException(SR.DrawListAlreadyActive);
        }

        _activeDrawList = new DrawListState
        {
            Id = _nextDrawListId++,
            Width = width,
            Height = height,
            FramebufferFormat = framebufferFormat
        };

        return _activeDrawList.Id;
    }

    private DrawListState GetDrawList(long drawListId)
    {
        DrawListState? drawList = _activeDrawList;

        if (drawList is null || drawList.Id != drawListId)
        {
            throw new InvalidOperationException(SR.DrawListNotRecording(drawListId));
        }

        return drawList;
    }

    private void EnsureNoActiveDrawList()
    {
        if (_activeDrawList is not null)
        {
            throw new InvalidOperationException(SR.FramebufferAccessWhileDrawListActive);
        }
    }

    private static TextureSamples NormalizeSamples(TextureSamples samples) => samples switch
    {
        0 => TextureSamples.Samples1,
        TextureSamples.Samples1 or TextureSamples.Samples2 or TextureSamples.Samples4 or TextureSamples.Samples8 => samples,
        _ => throw new SalixBackendException(SR.UnsupportedSampleCount(samples))
    };

    private DummyTextureResource GetColorAttachment(DummyFramebufferResource framebuffer, int colorAttachmentIndex)
    {
        if (colorAttachmentIndex < 0 || colorAttachmentIndex >= framebuffer.ColorAttachmentIds.Length)
        {
            throw new InvalidOperationException(SR.FramebufferColorAttachmentIndexOutOfRange(
                colorAttachmentIndex, framebuffer.ColorAttachmentIds.Length));
        }

        return Get<DummyTextureResource>(framebuffer.ColorAttachmentIds[colorAttachmentIndex]);
    }

    private T Get<T>(ResourceId resourceId)
        where T : DummyResource
    {
        if (_resources.TryGet(resourceId, out DummyResource? resource) && resource is T typed)
        {
            return typed;
        }

        throw new InvalidOperationException(SR.ResourceTypeMismatch(resourceId, typeof(T).Name));
    }

    private sealed class DrawListState
    {
        public long Id;
        public int Width;
        public int Height;
        public required FramebufferFormat FramebufferFormat;
        public byte StencilReference;
        public ResourceId Pipeline = ResourceId.Invalid;
        public ResourceId VertexArray = ResourceId.Invalid;
        public ResourceId IndexArray = ResourceId.Invalid;
        public readonly SortedList<uint, ResourceId> UniformSets = [];
    }
}
