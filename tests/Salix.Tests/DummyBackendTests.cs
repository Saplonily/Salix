using Salix.Graphics.Dummy;
using Salix.Platform.Dummy;

namespace Salix.Tests;

/// <summary>
/// Behavior tests for the Dummy platform and graphics backends: a headless run advances frames and exits on
/// request, resources carry the same generational lifetime contract as the real backends, and draw lists validate
/// their bindings without touching a GPU.
/// </summary>
[TestClass]
public sealed class DummyBackendTests
{
    [TestMethod]
    public void Run_AdvancesFramesAndExitsWhenRequested()
    {
        using DummyPlatformBackend platform = new();
        using DummyGraphicsBackend graphics = new();
        RecordingGame game = new(new HostJournal());
        game.UpdateAction = (context, _) =>
        {
            if (game.Updates.Count >= 3)
            {
                context.Exit();
            }
        };

        using SalixApplication application = SalixApplicationBuilder.Create()
            .UsePlatform(platform)
            .UseGraphics(graphics)
            .ConfigureLoop(options => options.FixedUpdateRate = 0.0)
            .Build();

        application.Run(game);

        Assert.AreEqual(3, game.Updates.Count);
        Assert.AreEqual(3, game.Renders.Count);
        Assert.AreEqual("Dummy", application.PlatformName);
        Assert.AreEqual("Dummy", application.GraphicsName);
    }

    [TestMethod]
    public void Tick_DrivesSimulationFromSuppliedTimeWithoutDesktopPacing()
    {
        using SalixApplication app = SalixApplicationBuilder.Create()
            .UsePlatform(new DummyPlatformBackend())
            .UseGraphics(new DummyGraphicsBackend())
            .ConfigureGraphics(options => options.VerticalSync = VerticalSyncMode.Off)
            .ConfigureLoop(options =>
            {
                options.FixedUpdateRate = 60;
                options.TargetFrameRate = 30;
            })
            .Build();
        RecordingGame game = new(new HostJournal());
        app.Start(game);
        for (int frame = 0; frame < 600; frame++)
        {
            Assert.IsTrue(app.Tick(1.0 / 60));
        }

        Assert.HasCount(600, game.FixedUpdates);
        Assert.HasCount(600, game.Renders);
        Assert.AreEqual(10, game.Renders[^1].TotalSeconds, 1e-10);
        Assert.AreEqual(599UL, game.Renders[^1].FrameCount);
    }

    [TestMethod]
    public void Run_ExitsWhenTheWindowRequestsClose()
    {
        using DummyPlatformBackend platform = new();
        using DummyGraphicsBackend graphics = new();
        RecordingGame game = new(new HostJournal());
        game.UpdateAction = (_, _) =>
        {
            if (game.Updates.Count >= 2)
            {
                // The window type is internal to the Dummy assembly; close it through its public control surface.
                game.Window.GetType().GetMethod("RequestClose")!.Invoke(game.Window, null);
            }
        };

        using SalixApplication application = SalixApplicationBuilder.Create()
            .UsePlatform(platform)
            .UseGraphics(graphics)
            .ConfigureLoop(options => options.FixedUpdateRate = 0.0)
            .Build();

        application.Run(game);

        Assert.AreEqual(2, game.Updates.Count);
    }

    [TestMethod]
    public void Window_RecordsRequestsAndProvidesNoFeatures()
    {
        using DummyPlatformBackend platform = new();
        platform.Initialize();
        IPlatformWindow window = platform.CreateWindow(new WindowOptions { Width = 320, Height = 240 });

        Assert.AreEqual(320, window.ClientWidth);
        Assert.AreEqual(240, window.ClientHeight);
        Assert.AreEqual(1.0f, window.DpiScale);
        Assert.IsTrue(window.IsFocused);
        Assert.IsFalse(window.IsMinimized);
        Assert.IsFalse(window.IsClosing);
        Assert.AreEqual(NativePlatformKind.Unknown, window.NativeHandle.Kind);
        Assert.AreEqual(0, window.NativeHandle.WindowHandle);
        Assert.IsNull(window.GetFeature<IOpenGLPlatformContext>());

        window.Title = "Headless";
        Assert.AreEqual("Headless", window.Title);
        window.Resize(640, 480);
        window.SetCursorCaptured(true);
        window.Show();

        Assert.AreEqual(640, window.ClientWidth);
        Assert.AreEqual(480, window.ClientHeight);
        Assert.IsTrue(window.IsCursorCaptured);

        // The window type is internal to the Dummy assembly; close it through its public control surface.
        window.GetType().GetMethod("RequestClose")!.Invoke(window, null);
        Assert.IsTrue(window.IsClosing);
    }

    [TestMethod]
    public void Window_ModeChangesPreserveVirtualSizeAndResizeEventsReachGame()
    {
        using SalixApplication app = SalixApplicationBuilder.Create()
            .UsePlatform(new DummyPlatformBackend())
            .UseGraphics(new DummyGraphicsBackend())
            .ConfigureWindow(options =>
            {
                options.Width = 320;
                options.Height = 240;
                options.Mode = WindowMode.BorderlessFullscreen;
            })
            .Build();
        RecordingGame game = new(new HostJournal());
        app.Start(game);
        IPlatformWindow window = game.Window;
        Assert.IsTrue(window.CanChangeMode);
        Assert.AreEqual(WindowMode.BorderlessFullscreen, window.Mode);
        window.Resize(400, 300);
        Assert.IsTrue(window.TrySetMode(WindowMode.Windowed));
        Assert.AreEqual((320, 240), (window.ClientWidth, window.ClientHeight));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => window.TrySetMode((WindowMode)7));
        window.Resize(640, 480);
        window.Resize(800, 600);
        app.Tick(0);
        app.Tick(0);
        Assert.AreEqual((800, 600), game.Resizes.Single());
    }

    [TestMethod]
    public void CreateWindow_RequiresInitializeAndAllowsOneWindow()
    {
        using DummyPlatformBackend platform = new();

        Assert.ThrowsExactly<InvalidOperationException>(() => platform.CreateWindow(new WindowOptions()));

        platform.Initialize();
        _ = platform.CreateWindow(new WindowOptions());

        Assert.ThrowsExactly<InvalidOperationException>(() => platform.CreateWindow(new WindowOptions()));
    }

    [TestMethod]
    public void Resources_DisposalIsIdempotentAndInvalidatesTheObject()
    {
        using DummyPlatformBackend platform = new();
        using DummyGraphicsBackend graphics = new();
        platform.Initialize();
        IPlatformWindow window = platform.CreateWindow(new WindowOptions());
        RenderingDevice device = graphics.Initialize(window, new GraphicsOptions());

        Texture2D texture = new(device, 4, 4);
        texture.Dispose();
        using Texture2D replacement = new(device, 4, 4);
        texture.Dispose();
        Assert.ThrowsExactly<ObjectDisposedException>(() => texture.UpdateData(new byte[64]));
        replacement.UpdateData(new byte[64]);
    }

    [TestMethod]
    public void DrawList_ValidatesBindingsAndRecordingState()
    {
        using DummyPlatformBackend platform = new();
        using DummyGraphicsBackend graphics = new();
        platform.Initialize();
        IPlatformWindow window = platform.CreateWindow(new WindowOptions());
        RenderingDevice device = graphics.Initialize(window, new GraphicsOptions());

        using Texture2D color = new(device, TextureFormat.ColorAttachment(8, 8, DataFormat.R8G8B8A8Srgb, TextureSamples.Samples1));
        using Framebuffer framebuffer = new(device, [color]);
        using Shader vertexShader = new(device, ShaderStage.Vertex, "void main(){}"u8);
        using Shader fragmentShader = new(device, ShaderStage.Fragment, "void main(){}"u8);
        Assert.ThrowsExactly<SalixBackendException>(() => new ShaderProgram(device, fragmentShader, vertexShader));
        using ShaderProgram program = new(device, vertexShader, fragmentShader);
        VertexFormat vertexFormat = new([new VertexAttribute(0, "POSITION", 0, DataFormat.R32G32B32Float, 0, 12)]);
        using RenderPipeline pipeline = new(
            device, program, framebuffer.Format, vertexFormat,
            RenderPrimitive.Triangles, new(), new(), new(), new());
        using VertexBuffer vertexBuffer = new(device, 36);
        using VertexArray vertexArray = new(device, 3, vertexFormat, [vertexBuffer]);

        long drawListId = device.DrawListBegin(framebuffer, InitialAction.Clear, FinalAction.Read, InitialAction.Clear, FinalAction.Read, [new ClearColor(0, 0, 0, 1)]);

        Assert.ThrowsExactly<InvalidOperationException>(() => device.DrawListBeginForScreen());
        Assert.ThrowsExactly<InvalidOperationException>(() => framebuffer.ReadColor());
        Assert.ThrowsExactly<InvalidOperationException>(() => device.DrawListBindRenderPipeline(drawListId + 1, pipeline));

        device.DrawListBindRenderPipeline(drawListId, pipeline);
        device.DrawListBindVertexArray(drawListId, vertexArray);
        device.DrawListSetViewport(drawListId, 0, 0, 8, 8);
        device.DrawListDraw(drawListId);
        using IndexBuffer indices = new(device, 16, IndexBufferFormat.UInt16);
        using IndexArray windowed = new(device, indices, 2, 6);
        device.DrawListBindIndexArray(drawListId, windowed);
        device.DrawListDrawIndexed(drawListId, 3, firstIndex: 3, instances: 2);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => device.DrawListDrawIndexed(drawListId, 4, 3));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => device.DrawListDrawIndexed(drawListId, 2, uint.MaxValue));
        windowed.Dispose();
        using IndexArray replacement = new(device, indices, 0, 3);
        Assert.ThrowsExactly<InvalidOperationException>(() => device.DrawListDrawIndexed(drawListId, 3));
        device.DrawListEnd();

        Assert.ThrowsExactly<InvalidOperationException>(() => device.DrawListDraw(drawListId));

        byte[] pixels = framebuffer.ReadColor();
        Assert.AreEqual(8 * 8 * 4, pixels.Length);
        Assert.IsTrue(pixels.All(pixel => pixel == 0));
    }

    [TestMethod]
    public void DrawList_RejectsPipelineForAnotherFramebufferFormat()
    {
        using DummyPlatformBackend platform = new();
        using DummyGraphicsBackend graphics = new();
        platform.Initialize();
        IPlatformWindow window = platform.CreateWindow(new WindowOptions());
        RenderingDevice device = graphics.Initialize(window, new GraphicsOptions());

        using Texture2D color = new(device, TextureFormat.ColorAttachment(8, 8, DataFormat.R8G8B8A8Srgb, TextureSamples.Samples1));
        using Framebuffer framebuffer = new(device, [color]);
        using Shader vertexShader = new(device, ShaderStage.Vertex, "void main(){}"u8);
        using Shader fragmentShader = new(device, ShaderStage.Fragment, "void main(){}"u8);
        using ShaderProgram program = new(device, vertexShader, fragmentShader);
        VertexFormat vertexFormat = new([new VertexAttribute(0, "POSITION", 0, DataFormat.R32G32B32Float, 0, 12)]);
        FramebufferFormat otherFormat = new([new AttachmentFormat(DataFormat.R8G8B8A8Unorm)]);
        using RenderPipeline pipeline = new(
            device, program, otherFormat, vertexFormat,
            RenderPrimitive.Triangles, new(), new(), new(), new());

        long drawListId = device.DrawListBegin(framebuffer, InitialAction.Keep, FinalAction.Read, InitialAction.Keep, FinalAction.Read);

        Assert.ThrowsExactly<InvalidOperationException>(() => device.DrawListBindRenderPipeline(drawListId, pipeline));

        device.DrawListEnd();
    }

    [TestMethod]
    public void GetTextureSupport_RestrictsOperationsToTheRequestedUsageAndSampleCount()
    {
        using DummyPlatformBackend platform = new();
        using DummyGraphicsBackend graphics = new();
        platform.Initialize();
        using IPlatformWindow window = platform.CreateWindow(new WindowOptions());
        RenderingDevice device = graphics.Initialize(window, new GraphicsOptions());

        TextureFormat color = TextureFormat.ColorAttachment(8, 8);
        TextureSupport sampled = device.GetTextureSupport(color with { Usage = TextureUsageBits.Sampling });
        Assert.IsTrue(sampled.CanFilterLinearly);
        Assert.IsFalse(sampled.CanBlend || sampled.CanReadColor || sampled.CanResolveColor);
        TextureSupport attachment = device.GetTextureSupport(color with { Samples = 0 });
        Assert.IsTrue(attachment.CanBlend && attachment.CanReadColor);
        Assert.IsFalse(attachment.CanFilterLinearly || attachment.CanResolveColor);

        TextureFormat msaa = color with { Samples = TextureSamples.Samples4 };
        TextureSupport source = device.GetTextureSupport(msaa);
        Assert.IsTrue(source.CanResolveColor);
        Assert.IsFalse(source.CanReadColor || source.CanFilterLinearly);
        Assert.IsFalse(device.GetTextureSupport(msaa with { Mipmaps = 2 }).CanCreate);
        Assert.IsFalse(device.GetTextureSupport(msaa with { Usage = color.Usage | TextureUsageBits.Sampling }).CanCreate);
        Assert.IsFalse(device.GetTextureSupport(msaa with { Format = DataFormat.Depth24Stencil8 }).CanCreate);
        Assert.IsFalse(device.GetTextureSupport(color with { Usage = TextureUsageBits.DepthStencilAttachment }).CanCreate);
        Assert.IsFalse(device.GetTextureSupport(color with { Samples = (TextureSamples)3 }).CanCreate);
        Assert.IsFalse(device.GetTextureSupport(color with { Format = (DataFormat)999 }).CanCreate);
        Assert.IsFalse(device.GetTextureSupport(color with { Width = device.Capabilities.MaximumTexture2DSize + 1 }).CanCreate);
    }

    [TestMethod]
    public void CaptureBackbuffer_ReturnsZeroFilledPixelsForTheRequestedSize()
    {
        using DummyPlatformBackend platform = new();
        using DummyGraphicsBackend graphics = new();
        platform.Initialize();
        IPlatformWindow window = platform.CreateWindow(new WindowOptions());
        RenderingDevice device = graphics.Initialize(window, new GraphicsOptions());

        byte[] pixels = device.CaptureBackbuffer(4, 2);

        Assert.AreEqual(4 * 2 * 4, pixels.Length);
        Assert.IsTrue(pixels.All(pixel => pixel == 0));
    }
}
