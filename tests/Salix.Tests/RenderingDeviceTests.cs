namespace Salix.Tests;

[TestClass]
public sealed class RenderingDeviceTests
{
    [TestMethod]
    public void GetTextureSupport_RespectsShapeLimitsAndExactMipChainWithoutAllocatingTextures()
    {
        (RenderingDevice device, FakeRenderingDeviceBackend backend) = CreateDevice();
        GraphicsCapabilities limits = device.Capabilities;
        backend.QueryTextureSupport = format => new TextureSupport(
            canFilterLinearly: format.Format == DataFormat.R8Unorm, canBlend: false, canReadColor: false, canResolveColor: false);

        TextureFormat cube = new(DataFormat.R8Unorm, limits.MaximumTextureCubeSize, limits.MaximumTextureCubeSize,
            Type: TextureType.TextureCube);
        Assert.IsTrue(device.GetTextureSupport(cube).CanFilterLinearly);
        Assert.IsFalse(device.GetTextureSupport(cube with { Width = cube.Width - 1 }).CanCreate);
        Assert.IsFalse(device.GetTextureSupport(cube with { Width = cube.Width + 1, Height = cube.Height + 1 }).CanCreate);

        TextureFormat array = new(DataFormat.R8G8Unorm, 7, 2, ArrayLayers: limits.MaximumTextureArrayLayers,
            Mipmaps: 3, Type: TextureType.Texture2DArray);
        Assert.IsTrue(device.GetTextureSupport(array).CanCreate);
        Assert.IsFalse(device.GetTextureSupport(array).CanFilterLinearly);
        Assert.IsFalse(device.GetTextureSupport(array with { ArrayLayers = array.ArrayLayers + 1 }).CanCreate);
        Assert.IsFalse(device.GetTextureSupport(array with { Mipmaps = 4 }).CanCreate);
        Assert.IsFalse(device.GetTextureSupport(array with { Usage = TextureUsageBits.ColorAttachment }).CanCreate);

        TextureFormat volume = new(DataFormat.R8Unorm, 2, 2, Depth: 8, Mipmaps: 4, Type: TextureType.Texture3D);
        Assert.IsTrue(device.GetTextureSupport(volume).CanCreate);
        Assert.IsFalse(device.GetTextureSupport(volume with { Depth = limits.MaximumTexture3DSize + 1 }).CanCreate);
        Assert.IsNull(backend.LastTexture);
    }

    [TestMethod]
    public void RenderPipeline_WithoutIndependentBlendAcceptsSharedStatesAndRejectsDifferentOnes()
    {
        RenderingDevice device = new(new FakeRenderingDeviceBackend(supportsIndependentBlend: false));
        using ShaderProgram program = CreateProgram(device);
        AttachmentFormat color = new(DataFormat.R8G8B8A8Unorm);
        FramebufferFormat target = new(color, color);
        PipelineColorBlendAttachment blend = new(EnableBlend: true);
        RenderPipeline Create(PipelineColorBlendAttachment second) => new(device, program, target,
            VertexPositionTextureColor.Format, RenderPrimitive.Triangles, new(), new(), new(),
            new PipelineColorBlendState { Attachments = [blend, second] });

        using RenderPipeline shared = Create(blend);
        Assert.ThrowsExactly<SalixBackendException>(() => Create(default));
        Assert.ThrowsExactly<SalixBackendException>(() => Create(blend with { SourceAlphaBlendFactor = BlendFactor.Zero }));
    }

    [TestMethod]
    public void Texture2D_CreateForwardsRequestedFormatUsageAndPixels()
    {
        (RenderingDevice device, FakeRenderingDeviceBackend backend) = CreateDevice();
        byte[] pixels = [1, 2, 3, 4, 5, 6, 7, 8];

        using Texture2D texture = new(device, 2, 1, initialPixelData: pixels);

        Assert.AreEqual(2, texture.Width);
        Assert.AreEqual(1, texture.Height);
        Assert.AreEqual(DataFormat.R8G8B8A8Srgb, texture.Format.Format);
        Assert.AreEqual(TextureUsageBits.Sampling | TextureUsageBits.CanUpdate, texture.Format.Usage);
        Assert.AreEqual(1, texture.Format.Mipmaps);

        (TextureFormat Format, byte[] Data) created = backend.LastTexture!.Value;
        Assert.AreEqual(texture.Format, created.Format);
        CollectionAssert.AreEqual(pixels, created.Data);
    }

    [TestMethod]
    public void Texture2D_UpdateDataTargetsLayerZeroAndTheRequestedMipmap()
    {
        (RenderingDevice device, FakeRenderingDeviceBackend backend) = CreateDevice();
        using Texture2D texture = new(device, 1, 1);

        texture.UpdateData([9, 8, 7, 6], mipmap: 2);

        (ResourceId Texture, uint Layer, uint Mipmap, byte[] Data) update = backend.LastTextureUpdate!.Value;
        Assert.AreEqual(backend.LastCreated, update.Texture);
        Assert.AreEqual(0u, update.Layer);
        Assert.AreEqual(2u, update.Mipmap);
        CollectionAssert.AreEqual(new byte[] { 9, 8, 7, 6 }, update.Data);
    }

    [TestMethod]
    public void VertexBuffer_CreateAndUpdateDataForwardSizeDynamicsAndOffset()
    {
        (RenderingDevice device, FakeRenderingDeviceBackend backend) = CreateDevice();

        using VertexBuffer buffer = new(device, 16, [1, 2, 3, 4], isDynamic: true);

        Assert.AreEqual(16u, buffer.SizeInBytes);

        (uint SizeInBytes, byte[] Data, bool IsDynamic) created = backend.LastVertexBuffer!.Value;
        Assert.AreEqual(16u, created.SizeInBytes);
        Assert.IsTrue(created.IsDynamic);
        CollectionAssert.AreEqual(new byte[] { 1, 2, 3, 4 }, created.Data);

        buffer.UpdateData(4, [5, 6]);

        (ResourceId Buffer, uint OffsetInBytes, byte[] Data) update = backend.LastBufferUpdate!.Value;
        Assert.AreEqual(backend.LastCreated, update.Buffer);
        Assert.AreEqual(4u, update.OffsetInBytes);
        CollectionAssert.AreEqual(new byte[] { 5, 6 }, update.Data);
    }

    [TestMethod]
    public void IndexBuffer_CreateForwardsSizeAndElementFormat()
    {
        (RenderingDevice device, FakeRenderingDeviceBackend backend) = CreateDevice();

        using IndexBuffer buffer = new(device, 12, IndexBufferFormat.UInt16);

        Assert.AreEqual(12u, buffer.SizeInBytes);
        Assert.AreEqual(IndexBufferFormat.UInt16, buffer.Format);

        (uint SizeInBytes, IndexBufferFormat Format, byte[] Data, bool IsDynamic) created = backend.LastIndexBuffer!.Value;
        Assert.AreEqual(12u, created.SizeInBytes);
        Assert.AreEqual(IndexBufferFormat.UInt16, created.Format);
        Assert.IsFalse(created.IsDynamic);
    }

    [TestMethod]
    public void UniformBuffer_CreateForwardsRequestedSize()
    {
        (RenderingDevice device, FakeRenderingDeviceBackend backend) = CreateDevice();

        using UniformBuffer buffer = new(device, 64, [1, 2]);

        Assert.AreEqual(64u, buffer.SizeInBytes);

        (uint SizeInBytes, byte[] Data) created = backend.LastUniformBuffer!.Value;
        Assert.AreEqual(64u, created.SizeInBytes);
        CollectionAssert.AreEqual(new byte[] { 1, 2 }, created.Data);
    }

    [TestMethod]
    public void VertexArray_ExposesCountAndFormatAndForwardsBuffersAndOffsets()
    {
        (RenderingDevice device, FakeRenderingDeviceBackend backend) = CreateDevice();
        using VertexBuffer vertices = new(device, 104);
        ResourceId buffer = backend.LastCreated;

        using VertexArray array = new(device, 3, VertexPositionTextureColor.Format, [vertices], [8UL]);

        Assert.AreEqual(3u, array.VertexCount);
        Assert.AreEqual(VertexPositionTextureColor.Format, array.Format);

        (uint VertexCount, VertexFormat Format, ResourceId[] Buffers, ulong[] Offsets) created = backend.LastVertexArray!.Value;
        Assert.AreEqual(3u, created.VertexCount);
        Assert.AreEqual(array.Format, created.Format);
        CollectionAssert.AreEqual(new[] { buffer }, created.Buffers);
        CollectionAssert.AreEqual(new ulong[] { 8UL }, created.Offsets);
    }

    [TestMethod]
    public void IndexArray_ExposesCountAndForwardsBufferWindow()
    {
        (RenderingDevice device, FakeRenderingDeviceBackend backend) = CreateDevice();
        using IndexBuffer indices = new(device, 16);
        ResourceId buffer = backend.LastCreated;

        using IndexArray array = new(device, indices, 4, 3);

        Assert.AreEqual(3u, array.IndexCount);

        (ResourceId IndexBuffer, uint OffsetInBytes, uint IndexCount) created = backend.LastIndexArray!.Value;
        Assert.AreEqual(buffer, created.IndexBuffer);
        Assert.AreEqual(4u, created.OffsetInBytes);
        Assert.AreEqual(3u, created.IndexCount);
    }

    [TestMethod]
    public void Sampler_CreateExposesAndForwardsState()
    {
        (RenderingDevice device, FakeRenderingDeviceBackend backend) = CreateDevice();
        SamplerState state = new(
            MagnificationFilter: SamplerFilter.Nearest,
            MinificationFilter: SamplerFilter.Nearest,
            RepeatU: SamplerRepeatMode.MirroredRepeat,
            AnisotropyMaximum: 4.0f);

        using Sampler sampler = new(device, state);

        Assert.AreEqual(state, sampler.State);
        Assert.AreEqual(state, backend.LastSampler!.Value);
    }

    [TestMethod]
    public void ShaderProgram_ForwardsBothStagesAndTheirSharedBindings()
    {
        (RenderingDevice device, FakeRenderingDeviceBackend backend) = CreateDevice();
        ShaderUniformBlockBinding[] blocks = [new("Camera", 3), new("Surface", 3)];
        ShaderSamplerBinding[] samplers = [new("first", 2, 0), new("second", 2, 1)];
        using ShaderProgram program = new(device, new(ShaderFormat.Glsl330, "vertex"u8, "fragment"u8, blocks, samplers));

        var created = backend.LastShaderProgram!.Value;
        Assert.AreEqual(ShaderFormat.Glsl330, created.Format);
        CollectionAssert.AreEqual("vertex"u8.ToArray(), created.Vertex);
        CollectionAssert.AreEqual("fragment"u8.ToArray(), created.Fragment);
        CollectionAssert.AreEqual(blocks, created.UniformBlocks);
        CollectionAssert.AreEqual(samplers, created.Samplers);
    }

    [TestMethod]
    public void ShaderProgram_RejectsInvalidOrIncompatibleCodeBeforeCallingTheBackend()
    {
        (RenderingDevice device, FakeRenderingDeviceBackend backend) = CreateDevice();
        Assert.ThrowsExactly<ArgumentException>(() => new ShaderProgram(device, default));
        Assert.ThrowsExactly<ArgumentException>(() => new ShaderProgram(device, new(ShaderFormat.Glsl330, "v"u8, [])));
        Assert.ThrowsExactly<ArgumentException>(() => new ShaderProgram(device, new(ShaderFormat.Hlsl50, "v"u8, "f"u8)));
        Assert.ThrowsExactly<ArgumentException>(() => new ShaderProgram(device, new(ShaderFormat.Glsl330, "v"u8, "f"u8,
            samplers: [new("image", 0, 0), new("image", 1, 0)])));
        Assert.IsNull(backend.LastShaderProgram);
    }

    [TestMethod]
    public void UniformSet_ForwardsProgramAndBindings()
    {
        (RenderingDevice device, FakeRenderingDeviceBackend backend) = CreateDevice();
        using ShaderProgram program = CreateProgram(device);
        ResourceId linked = backend.LastCreated;

        using UniformBuffer buffer = new(device, 32);
        ResourceId uniformBuffer = backend.LastCreated;
        using Texture2D texture = new(device, 1, 1);
        ResourceId image = backend.LastCreated;
        using Sampler sampler = new(device, SamplerState.LinearClamp);
        ResourceId sampling = backend.LastCreated;
        BoundUniform[] uniforms = [new BoundUniform(0, buffer), new BoundUniform(1, texture, sampler)];
        using UniformSet set = new(device, uniforms, program, setIndex: 1);

        var created = backend.LastUniformSet!.Value;
        Assert.AreEqual(linked, created.ShaderProgram);
        Assert.AreEqual(1u, created.SetIndex);
        Assert.AreEqual(new BackendUniform(UniformType.UniformBuffer, 0, uniformBuffer), created.Uniforms[0]);
        Assert.AreEqual(new BackendUniform(UniformType.SamplerWithTexture, 1, image, sampling), created.Uniforms[1]);

        using Sampler foreign = new(CreateDevice().Device, SamplerState.NearestClamp);
        Assert.ThrowsExactly<ArgumentException>(() => new UniformSet(device, [new BoundUniform(0, texture, foreign)], program, 0));
        sampler.Dispose();
        Assert.ThrowsExactly<ObjectDisposedException>(() => new UniformSet(device, uniforms, program, 0));
    }

    [TestMethod]
    public void FramebufferFormat_UsesOrderedAttachmentValuesIndependentOfDeviceAndExtent()
    {
        AttachmentFormat color = new(DataFormat.R8G8B8A8Srgb);
        AttachmentFormat depth = new(DataFormat.Depth24Stencil8);
        AttachmentFormat[] input = [color, depth];
        FramebufferFormat layout = new(input);
        input[0] = depth;
        Assert.AreNotEqual(layout, new FramebufferFormat(input));
        Assert.AreNotEqual(layout, new FramebufferFormat(depth, color));
        Assert.AreNotEqual(layout, new FramebufferFormat(color with { Samples = TextureSamples.Samples4 }, depth));
        HashSet<FramebufferFormat> layouts = [layout];
        foreach (int size in new[] { 4, 8 })
        {
            RenderingDevice device = CreateDevice().Device;
            using Texture2D image = new(device, TextureFormat.ColorAttachment(size, size));
            using Texture2D stencil = new(device, TextureFormat.DepthStencil(size, size));
            using Framebuffer target = new(device, [image, stencil]);
            Assert.IsTrue(layouts.Contains(target.Format));
        }
    }

    [TestMethod]
    public void Framebuffer_RejectsResolveToAnotherDeviceEvenWhenHandlesMatch()
    {
        (RenderingDevice firstDevice, _) = CreateDevice();
        (RenderingDevice secondDevice, _) = CreateDevice();
        using Texture2D firstColor = new(firstDevice, TextureFormat.ColorAttachment(4, 4, DataFormat.R8G8B8A8Unorm, TextureSamples.Samples4));
        using Texture2D secondColor = new(secondDevice, TextureFormat.ColorAttachment(4, 4, DataFormat.R8G8B8A8Unorm, TextureSamples.Samples1));
        using Framebuffer source = new(firstDevice, [firstColor]);
        using Framebuffer destination = new(secondDevice, [secondColor]);

        Assert.ThrowsExactly<ArgumentException>(() => source.ResolveColorTo(destination));
    }

    [TestMethod]
    public void Framebuffer_CannotReadAfterDisposal()
    {
        (RenderingDevice device, _) = CreateDevice();
        using Texture2D color = new(device, TextureFormat.ColorAttachment(4, 4, DataFormat.R8G8B8A8Unorm, TextureSamples.Samples1));
        using Framebuffer framebuffer = new(device, [color]);
        framebuffer.Dispose();

        Assert.ThrowsExactly<ObjectDisposedException>(() => framebuffer.ReadColor());
    }

    [TestMethod]
    public void RenderPipeline_CreateForwardsFormatsAndPipelineStates()
    {
        (RenderingDevice device, FakeRenderingDeviceBackend backend) = CreateDevice();
        using ShaderProgram program = CreateProgram(device);
        ResourceId programId = backend.LastCreated;
        PipelineRasterizationState rasterization = new(Wireframe: true, CullMode: PolygonCullMode.Disabled, FrontFace: PolygonFrontFace.Clockwise);
        PipelineDepthStencilState depthStencil = new(EnableDepthTest: false, EnableDepthWrite: false, DepthCompareOperator: CompareOperator.GreaterOrEqual);
        PipelineColorBlendState colorBlend = new() { Attachments = [new PipelineColorBlendAttachment(EnableBlend: true), new PipelineColorBlendAttachment()] };

        FramebufferFormat target = new(new AttachmentFormat(DataFormat.R8G8B8A8Srgb, TextureSamples.Samples4),
            new AttachmentFormat(DataFormat.R8G8B8A8Unorm, TextureSamples.Samples4));
        using RenderPipeline pipeline = new(
            device,
            program,
            target,
            VertexPositionTextureColor.Format,
            RenderPrimitive.TriangleStrip,
            rasterization,
            new PipelineMultisampleState(TextureSamples.Samples4),
            depthStencil,
            colorBlend);

        Assert.AreEqual(RenderPrimitive.TriangleStrip, pipeline.Primitive);

        RenderPipelineRequest request = backend.LastRenderPipeline ?? throw new AssertFailedException("RenderPipelineCreate was not called.");
        Assert.AreEqual(programId, request.ShaderProgram);
        Assert.AreEqual(target, request.FramebufferFormat);
        Assert.AreEqual(VertexPositionTextureColor.Format, request.VertexFormat);
        Assert.AreEqual(RenderPrimitive.TriangleStrip, request.Primitive);
        Assert.AreEqual(rasterization, request.Rasterization);
        Assert.AreEqual(TextureSamples.Samples4, request.Multisample.SampleCount);
        Assert.AreEqual(depthStencil, request.DepthStencil);
        Assert.AreEqual(2, request.ColorBlend.Attachments.Length);
        Assert.IsTrue(request.ColorBlend.Attachments[0].EnableBlend);
    }

    [TestMethod]
    public void VertexFormat_CopiesAndComparesTheEntireAttributeSequence()
    {
        VertexAttribute[] attributes =
        [
            new VertexAttribute(0, DataFormat.R32G32B32Float, 0, 12),
            new VertexAttribute(1, DataFormat.R32G32B32A32Float, 12, 12, VertexFrequency.Instance)
        ];

        VertexFormat layout = new(attributes);
        HashSet<VertexFormat> formats = [layout];
        Assert.IsTrue(formats.Contains(new VertexFormat(attributes)));
        attributes[1] = attributes[1] with { Frequency = VertexFrequency.Vertex };
        Assert.IsFalse(formats.Contains(new VertexFormat(attributes)));
        Assert.AreEqual(VertexFrequency.Instance, layout.Attributes[1].Frequency);
    }

    [TestMethod]
    public void IndexArray_RequiresAnAlignedWindowInsideItsBuffer()
    {
        using IndexBuffer indices = new(CreateDevice().Device, 12, IndexBufferFormat.UInt32);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new IndexArray(indices.Device, indices, 2, 1));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new IndexArray(indices.Device, indices, 4, 3));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new IndexArray(indices.Device, indices, 0, uint.MaxValue));
    }

    [TestMethod]
    public void DrawList_RecordsCommandsInOrderOnTheSameDrawList()
    {
        (RenderingDevice device, FakeRenderingDeviceBackend backend) = CreateDevice();
        using ShaderProgram program = CreateProgram(device);
        using VertexBuffer vertices = new(device, 96);
        using IndexBuffer indices = new(device, 12);
        using VertexArray vertexArray = new(device, 3, VertexPositionTextureColor.Format, [vertices]);
        using IndexArray indexArray = new(device, indices, 0, 3);
        using UniformBuffer buffer = new(device, 16);
        using UniformSet set = new(device, [new BoundUniform(0, buffer)], program, 0);
        using RenderPipeline pipeline = new(device, program, device.ScreenFormat, vertexArray.Format,
            RenderPrimitive.Triangles, new(), new(), new(), new());
        ClearColor clearColor = new(0.1f, 0.2f, 0.3f, 1.0f);

        long drawList = device.DrawListBeginForScreen(0, clearColor, 0.5f, 3);
        device.DrawListBindRenderPipeline(drawList, pipeline);
        device.DrawListBindVertexArray(drawList, vertexArray);
        device.DrawListBindIndexArray(drawList, indexArray);
        device.DrawListBindUniformSet(drawList, set, 0);
        device.DrawListSetViewport(drawList, 0.0f, 0.0f, 64.0f, 32.0f);
        device.DrawListSetScissor(drawList, 1, 2, 3, 4);
        device.DrawListDrawIndexed(drawList, 2, firstIndex: 1, instances: 2);
        device.DrawListEnd();

        CollectionAssert.AreEqual(
            new[] { "BindRenderPipeline", "BindVertexArray", "BindIndexArray", "BindUniformSet", "SetViewport", "SetScissor", "DrawIndexed", "End" },
            backend.DrawListCalls);

        (int ScreenIndex, ClearColor? ClearColor, float ClearDepth, uint ClearStencil) screen = backend.LastScreenDrawList!.Value;
        Assert.AreEqual(0, screen.ScreenIndex);
        Assert.AreEqual(clearColor, screen.ClearColor!.Value);
        Assert.AreEqual(0.5f, screen.ClearDepth);
        Assert.AreEqual(3u, screen.ClearStencil);

        Assert.AreEqual(drawList, backend.LastBoundPipeline!.Value.DrawListId);
        Assert.AreEqual(drawList, backend.LastBoundVertexArray!.Value.DrawListId);
        Assert.AreEqual(drawList, backend.LastBoundIndexArray!.Value.DrawListId);
        Assert.AreEqual(drawList, backend.LastBoundUniformSet!.Value.DrawListId);
        Assert.AreEqual(0u, backend.LastBoundUniformSet!.Value.SetIndex);

        Assert.AreEqual(drawList, backend.LastViewport!.Value.DrawListId);
        Assert.AreEqual((0.0f, 0.0f, 64.0f, 32.0f), (backend.LastViewport!.Value.X, backend.LastViewport!.Value.Y, backend.LastViewport!.Value.Width, backend.LastViewport!.Value.Height));
        Assert.AreEqual((1, 2, 3, 4), (backend.LastScissor!.Value.X, backend.LastScissor!.Value.Y, backend.LastScissor!.Value.Width, backend.LastScissor!.Value.Height));
        Assert.AreEqual((drawList, 2u, 1u, 2u), backend.LastIndexedDraw!.Value);
    }

    [TestMethod]
    public void DrawListBegin_ForwardsAttachmentActionsAndClearColors()
    {
        (RenderingDevice device, FakeRenderingDeviceBackend backend) = CreateDevice();
        using Texture2D color = new(device, 4, 4, usage: TextureUsageBits.ColorAttachment);
        using Framebuffer framebuffer = new(device, [color]);
        ClearColor[] clearColors = [new ClearColor(0.0f, 0.0f, 0.0f, 1.0f), new ClearColor(1.0f, 1.0f, 1.0f, 1.0f)];

        long drawList = device.DrawListBegin(
            framebuffer,
            InitialAction.Clear,
            FinalAction.Discard,
            InitialAction.Keep,
            FinalAction.Read,
            clearColors,
            0.75f,
            2);

        Assert.IsGreaterThan(0L, drawList);

        (ResourceId Framebuffer, InitialAction InitialColor, FinalAction FinalColor, InitialAction InitialDepth, FinalAction FinalDepth, ClearColor[] ClearColors, float ClearDepth, uint ClearStencil) created = backend.LastOffscreenDrawList!.Value;
        Assert.AreEqual(backend.LastCreated, created.Framebuffer);
        Assert.AreEqual(InitialAction.Clear, created.InitialColor);
        Assert.AreEqual(FinalAction.Discard, created.FinalColor);
        Assert.AreEqual(InitialAction.Keep, created.InitialDepth);
        Assert.AreEqual(FinalAction.Read, created.FinalDepth);
        CollectionAssert.AreEqual(clearColors, created.ClearColors);
        Assert.AreEqual(0.75f, created.ClearDepth);
        Assert.AreEqual(2u, created.ClearStencil);
    }

    [TestMethod]
    public void CaptureBackbuffer_ForwardsSizeAndReturnsBackendPixels()
    {
        (RenderingDevice device, FakeRenderingDeviceBackend backend) = CreateDevice();
        byte[] expected = [1, 2, 3, 4];
        backend.Backbuffer = expected;

        byte[] pixels = device.CaptureBackbuffer(16, 8);

        CollectionAssert.AreEqual(expected, pixels);
        Assert.AreEqual((16, 8), backend.LastCaptureSize!.Value);
    }

    private static (RenderingDevice Device, FakeRenderingDeviceBackend Backend) CreateDevice()
    {
        FakeRenderingDeviceBackend backend = new();
        return (new RenderingDevice(backend), backend);
    }

    private static ShaderProgram CreateProgram(RenderingDevice device)
        => new(device, new(ShaderFormat.Glsl330, "vertex"u8, "fragment"u8));
}
