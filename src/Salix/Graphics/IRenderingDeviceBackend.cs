namespace Salix;

/// <summary>
/// Backend implementation contract behind <see cref="RenderingDevice"/>. Graphics backends implement it; the core library owns handle wrappers and lifetime,
/// and the graphics-API-agnostic type system.
/// </summary>
public interface IRenderingDeviceBackend
{
    string BackendName { get; }
    GraphicsCapabilities Capabilities { get; }

    // --- Textures ---
    /// <summary>Queries backend support after the device has checked the shape, limits and attachment usage.</summary>
    TextureSupport GetTextureSupport(in TextureFormat format);

    ResourceId TextureCreate(in TextureFormat format, ReadOnlySpan<byte> initialData);

    void TextureUpdate(ResourceId texture, uint layer, uint mipmap, ReadOnlySpan<byte> data);

    // --- Buffers and vertex/index arrays ---
    ResourceId VertexBufferCreate(uint sizeInBytes, ReadOnlySpan<byte> data, bool isDynamic);

    ResourceId IndexBufferCreate(uint sizeInBytes, IndexBufferFormat format, ReadOnlySpan<byte> data, bool isDynamic);

    ResourceId UniformBufferCreate(uint sizeInBytes, ReadOnlySpan<byte> data);

    void BufferUpdate(ResourceId buffer, uint offsetInBytes, ReadOnlySpan<byte> data);

    ResourceId VertexArrayCreate(uint vertexCount, VertexFormat vertexFormat, ReadOnlySpan<ResourceId> vertexBuffers, ReadOnlySpan<ulong> offsets);

    ResourceId IndexArrayCreate(ResourceId indexBuffer, uint offsetInBytes, uint indexCount);

    // --- Samplers, shaders, and uniform sets ---
    ResourceId SamplerCreate(in SamplerState state);

    ResourceId ShaderCreateFromSpirv(ShaderStage stage, ReadOnlySpan<byte> spirv, string entryPoint);

    ResourceId ShaderProgramCreate(ResourceId vertexShader, ResourceId fragmentShader);

    ResourceId UniformSetCreate(ReadOnlySpan<BackendUniform> uniforms, ResourceId shaderProgram, uint setIndex);

    // --- Framebuffers and render pipelines ---
    FramebufferFormat FramebufferGetFormat(ResourceId framebuffer);

    ResourceId FramebufferCreate(ReadOnlySpan<ResourceId> textures, FramebufferFormat? formatOverride);

    /// <inheritdoc cref="Framebuffer.ReadColor"/>
    byte[] FramebufferReadColor(ResourceId framebuffer, int colorAttachmentIndex);

    /// <inheritdoc cref="Framebuffer.ResolveColorTo"/>
    void FramebufferResolveColor(ResourceId source, int sourceColorAttachmentIndex, ResourceId destination, int destinationColorAttachmentIndex);

    FramebufferFormat ScreenFormat { get; }

    ResourceId RenderPipelineCreate(
        ResourceId shaderProgram,
        FramebufferFormat framebufferFormat,
        VertexFormat vertexFormat,
        RenderPrimitive primitive,
        in PipelineRasterizationState rasterizationState,
        in PipelineMultisampleState multisampleState,
        in PipelineDepthStencilState depthStencilState,
        PipelineColorBlendState colorBlendState);

    // --- Resource release ---
    void FreeResource(ResourceId resourceId);

    // --- DrawList recording ---
    long DrawListBeginForScreen(int screenIndex, ClearColor? clearColor, float clearDepth, uint clearStencil);

    long DrawListBegin(
        ResourceId framebuffer,
        InitialAction initialColorAction,
        FinalAction finalColorAction,
        InitialAction initialDepthAction,
        FinalAction finalDepthAction,
        ReadOnlySpan<ClearColor> clearColors,
        float clearDepth,
        uint clearStencil);

    void DrawListBindRenderPipeline(long drawListId, ResourceId renderPipeline);

    void DrawListBindVertexArray(long drawListId, ResourceId vertexArray);

    void DrawListBindIndexArray(long drawListId, ResourceId indexArray);

    void DrawListBindUniformSet(long drawListId, ResourceId uniformSet, uint setIndex);

    void DrawListSetViewport(long drawListId, float x, float y, float width, float height);

    void DrawListSetScissor(long drawListId, int x, int y, int width, int height);

    void DrawListSetStencilReference(long drawListId, byte reference);

    void DrawListDraw(long drawListId, uint instances, uint proceduralVertexCount);

    void DrawListDrawIndexed(long drawListId, uint indexCount, uint firstIndex, uint instances);

    void DrawListEnd();

    /// <summary>Reads back the current backbuffer and returns RGBA8 data ordered from the top row down.</summary>
    byte[] CaptureBackbuffer(int width, int height);
}
