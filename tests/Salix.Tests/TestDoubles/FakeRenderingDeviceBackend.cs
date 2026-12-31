namespace Salix.Tests;

/// <summary>
/// Rendering device backend double. Every call records its arguments so tests can verify what the handle wrappers and
/// <see cref="RenderingDevice"/> forward without a GPU.
/// </summary>
internal sealed class FakeRenderingDeviceBackend : IRenderingDeviceBackend
{
    private ulong _nextResourceId;
    private long _nextDrawListId = 1;

    public string BackendName => "FakeRenderingDevice";

    public FakeRenderingDeviceBackend(bool supportsIndependentBlend = true)
    {
        Capabilities = new GraphicsCapabilities(
            maximumTexture2DSize: 4096, maximumTexture3DSize: 256, maximumTextureCubeSize: 2048,
            maximumTextureArrayLayers: 128, maximumColorAttachments: 4, maximumVertexAttributes: 16,
            maximumUniformBufferSize: 16384, maximumFragmentTextureUnits: 16, maximumAnisotropy: 1,
            supportsWireframe: true, supportsDepthClamp: true, supportsIndependentBlend: supportsIndependentBlend, supportsClampToBorder: false);
    }

    public GraphicsCapabilities Capabilities { get; }

    public Func<TextureFormat, TextureSupport> QueryTextureSupport { get; set; } = _ => default;

    public TextureSupport GetTextureSupport(in TextureFormat format) => QueryTextureSupport(format);

    public (TextureFormat Format, byte[] Data)? LastTexture { get; private set; }

    public (ResourceId Texture, uint Layer, uint Mipmap, byte[] Data)? LastTextureUpdate { get; private set; }

    public (uint SizeInBytes, byte[] Data, bool IsDynamic)? LastVertexBuffer { get; private set; }

    public (uint SizeInBytes, IndexBufferFormat Format, byte[] Data, bool IsDynamic)? LastIndexBuffer { get; private set; }

    public (uint SizeInBytes, byte[] Data)? LastUniformBuffer { get; private set; }

    public (ResourceId Buffer, uint OffsetInBytes, byte[] Data)? LastBufferUpdate { get; private set; }

    public ResourceId LastCreated => new(_nextResourceId);

    public (uint VertexCount, VertexFormat VertexFormat, ResourceId[] Buffers, ulong[] Offsets)? LastVertexArray { get; private set; }

    public (ResourceId IndexBuffer, uint OffsetInBytes, uint IndexCount)? LastIndexArray { get; private set; }

    public SamplerState? LastSampler { get; private set; }

    public (ShaderStage Stage, byte[] Code, string EntryPoint)? LastShaderSpirv { get; private set; }

    public (ResourceId Vertex, ResourceId Fragment)? LastShaderProgram { get; private set; }

    public (BackendUniform[] Uniforms, ResourceId ShaderProgram, uint SetIndex)? LastUniformSet { get; private set; }

    private readonly Dictionary<ResourceId, TextureFormat> _textures = [];
    private readonly Dictionary<ResourceId, FramebufferFormat> _formats = [];

    public (ResourceId[] Textures, FramebufferFormat? FormatOverride)? LastFramebuffer { get; private set; }

    public RenderPipelineRequest? LastRenderPipeline { get; private set; }

    public List<ResourceId> FreedResources { get; } = [];

    public (int ScreenIndex, ClearColor? ClearColor, float ClearDepth, uint ClearStencil)? LastScreenDrawList { get; private set; }

    public (ResourceId Framebuffer, InitialAction InitialColor, FinalAction FinalColor, InitialAction InitialDepth, FinalAction FinalDepth, ClearColor[] ClearColors, float ClearDepth, uint ClearStencil)? LastOffscreenDrawList { get; private set; }

    public List<string> DrawListCalls { get; } = [];

    public (long DrawListId, ResourceId Resource)? LastBoundPipeline { get; private set; }

    public (long DrawListId, ResourceId Resource)? LastBoundVertexArray { get; private set; }

    public (long DrawListId, ResourceId Resource)? LastBoundIndexArray { get; private set; }

    public (long DrawListId, ResourceId Resource, uint SetIndex)? LastBoundUniformSet { get; private set; }

    public (long DrawListId, float X, float Y, float Width, float Height)? LastViewport { get; private set; }

    public (long DrawListId, int X, int Y, int Width, int Height)? LastScissor { get; private set; }

    public (long DrawListId, uint IndexCount, uint FirstIndex, uint Instances)? LastIndexedDraw { get; private set; }

    public byte[] Backbuffer { get; set; } = [];

    public (int Width, int Height)? LastCaptureSize { get; private set; }

    public ResourceId TextureCreate(in TextureFormat format, ReadOnlySpan<byte> initialData)
    {
        LastTexture = (format, initialData.ToArray());
        ResourceId id = NextResourceId();
        _textures.Add(id, format);
        return id;
    }

    public void TextureUpdate(ResourceId texture, uint layer, uint mipmap, ReadOnlySpan<byte> data)
        => LastTextureUpdate = (texture, layer, mipmap, data.ToArray());

    public ResourceId VertexBufferCreate(uint sizeInBytes, ReadOnlySpan<byte> data, bool isDynamic)
    {
        LastVertexBuffer = (sizeInBytes, data.ToArray(), isDynamic);
        return NextResourceId();
    }

    public ResourceId IndexBufferCreate(uint sizeInBytes, IndexBufferFormat format, ReadOnlySpan<byte> data, bool isDynamic)
    {
        LastIndexBuffer = (sizeInBytes, format, data.ToArray(), isDynamic);
        return NextResourceId();
    }

    public ResourceId UniformBufferCreate(uint sizeInBytes, ReadOnlySpan<byte> data)
    {
        LastUniformBuffer = (sizeInBytes, data.ToArray());
        return NextResourceId();
    }

    public void BufferUpdate(ResourceId buffer, uint offsetInBytes, ReadOnlySpan<byte> data)
        => LastBufferUpdate = (buffer, offsetInBytes, data.ToArray());

    public ResourceId VertexArrayCreate(uint vertexCount, VertexFormat vertexFormat, ReadOnlySpan<ResourceId> vertexBuffers, ReadOnlySpan<ulong> offsets)
    {
        LastVertexArray = (vertexCount, vertexFormat, vertexBuffers.ToArray(), offsets.ToArray());
        return NextResourceId();
    }

    public ResourceId IndexArrayCreate(ResourceId indexBuffer, uint offsetInBytes, uint indexCount)
    {
        LastIndexArray = (indexBuffer, offsetInBytes, indexCount);
        return NextResourceId();
    }

    public ResourceId SamplerCreate(in SamplerState state)
    {
        LastSampler = state;
        return NextResourceId();
    }

    public ResourceId ShaderCreateFromSpirv(ShaderStage stage, ReadOnlySpan<byte> spirv, string entryPoint)
    {
        LastShaderSpirv = (stage, spirv.ToArray(), entryPoint);
        return NextResourceId();
    }

    public ResourceId ShaderProgramCreate(ResourceId vertexShader, ResourceId fragmentShader)
    {
        LastShaderProgram = (vertexShader, fragmentShader);
        return NextResourceId();
    }

    public ResourceId UniformSetCreate(ReadOnlySpan<BackendUniform> uniforms, ResourceId shaderProgram, uint setIndex)
    {
        LastUniformSet = (uniforms.ToArray(), shaderProgram, setIndex);
        return NextResourceId();
    }

    public FramebufferFormat FramebufferGetFormat(ResourceId framebuffer) => _formats[framebuffer];

    public ResourceId FramebufferCreate(ReadOnlySpan<ResourceId> textures, FramebufferFormat? formatOverride)
    {
        ResourceId[] ids = textures.ToArray();
        LastFramebuffer = (ids, formatOverride);
        ResourceId id = NextResourceId();
        _formats.Add(id, formatOverride ?? new FramebufferFormat(Array.ConvertAll(ids, texture =>
            new AttachmentFormat(_textures[texture].Format, _textures[texture].Samples))));
        return id;
    }

    public byte[] FramebufferReadColor(ResourceId framebuffer, int colorAttachmentIndex) => [];

    public void FramebufferResolveColor(ResourceId source, int sourceColorAttachmentIndex, ResourceId destination, int destinationColorAttachmentIndex)
    {
    }

    public FramebufferFormat ScreenFormat { get; } = new(
        new AttachmentFormat(DataFormat.R8G8B8A8Srgb), new AttachmentFormat(DataFormat.Depth24Stencil8));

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
        LastRenderPipeline = new RenderPipelineRequest(
            shaderProgram,
            framebufferFormat,
            vertexFormat,
            primitive,
            rasterizationState,
            multisampleState,
            depthStencilState,
            colorBlendState);

        return NextResourceId();
    }

    public void FreeResource(ResourceId resourceId) => FreedResources.Add(resourceId);

    public long DrawListBeginForScreen(int screenIndex, ClearColor? clearColor, float clearDepth, uint clearStencil)
    {
        LastScreenDrawList = (screenIndex, clearColor, clearDepth, clearStencil);
        return NextDrawListId();
    }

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
        LastOffscreenDrawList = (framebuffer, initialColorAction, finalColorAction, initialDepthAction, finalDepthAction, clearColors.ToArray(), clearDepth, clearStencil);
        return NextDrawListId();
    }

    public void DrawListBindRenderPipeline(long drawListId, ResourceId renderPipeline)
    {
        LastBoundPipeline = (drawListId, renderPipeline);
        DrawListCalls.Add("BindRenderPipeline");
    }

    public void DrawListBindVertexArray(long drawListId, ResourceId vertexArray)
    {
        LastBoundVertexArray = (drawListId, vertexArray);
        DrawListCalls.Add("BindVertexArray");
    }

    public void DrawListBindIndexArray(long drawListId, ResourceId indexArray)
    {
        LastBoundIndexArray = (drawListId, indexArray);
        DrawListCalls.Add("BindIndexArray");
    }

    public void DrawListBindUniformSet(long drawListId, ResourceId uniformSet, uint setIndex)
    {
        LastBoundUniformSet = (drawListId, uniformSet, setIndex);
        DrawListCalls.Add("BindUniformSet");
    }

    public void DrawListSetViewport(long drawListId, float x, float y, float width, float height)
    {
        LastViewport = (drawListId, x, y, width, height);
        DrawListCalls.Add("SetViewport");
    }

    public void DrawListSetScissor(long drawListId, int x, int y, int width, int height)
    {
        LastScissor = (drawListId, x, y, width, height);
        DrawListCalls.Add("SetScissor");
    }

    public void DrawListSetStencilReference(long drawListId, byte reference)
    {
    }

    public void DrawListDraw(long drawListId, uint instances, uint proceduralVertexCount)
        => DrawListCalls.Add("Draw");

    public void DrawListDrawIndexed(long drawListId, uint indexCount, uint firstIndex, uint instances)
    {
        LastIndexedDraw = (drawListId, indexCount, firstIndex, instances);
        DrawListCalls.Add("DrawIndexed");
    }

    public void DrawListEnd() => DrawListCalls.Add("End");

    public byte[] CaptureBackbuffer(int width, int height)
    {
        LastCaptureSize = (width, height);
        return Backbuffer;
    }

    private ResourceId NextResourceId() => new(++_nextResourceId);

    private long NextDrawListId() => _nextDrawListId++;
}
