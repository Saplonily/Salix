using System.Numerics;
using Salix.Graphics.OpenGLES30;
using Salix.Rendering;

namespace Salix.Tests.Graphics;

[TestClass]
public sealed class OpenGLES30Tests
{
    [TestInitialize]
    public void RequireEgl()
    {
        if (Environment.GetEnvironmentVariable("SALIX_TEST_GLES") != "1")
            Assert.Inconclusive("Set SALIX_TEST_GLES=1 with an ES 3.0 EGL implementation available.");
    }

    [TestMethod]
    public void Initialize_MissingRequiredEntryPointReportsNameAndReleasesContext()
    {
        using EglTestWindow window = new() { MissingEntryPoint = "glDrawElements" };
        using OpenGLES30GraphicsBackend graphics = new();
        SalixBackendException error = Assert.ThrowsExactly<SalixBackendException>(() =>
            graphics.Initialize(window, new GraphicsOptions { UseSrgbBackbuffer = false }));
        StringAssert.Contains(error.Message, window.MissingEntryPoint);
        Assert.IsFalse(window.HasContext);
    }

    [TestMethod]
    public void Initialize_RejectsLinearSurfaceWhenSrgbWasRequested()
    {
        using EglTestWindow window = new();
        using OpenGLES30GraphicsBackend graphics = new();
        SalixBackendException error = Assert.ThrowsExactly<SalixBackendException>(() =>
            graphics.Initialize(window, new GraphicsOptions { UseSrgbBackbuffer = true }));
        StringAssert.Contains(error.Message, "Srgb");
        StringAssert.Contains(error.Message, "Linear");
    }

    [TestMethod]
    public void Canvas_BgraUploadAndUpdateSurviveSrgbPassAndBackbufferRevalidation()
    {
        using EglTestWindow window = new();
        using OpenGLES30GraphicsBackend graphics = new();
        RenderingDevice device = graphics.Initialize(window, new GraphicsOptions { UseSrgbBackbuffer = false });
        using Renderer2D renderer = new(device);
        using Texture2D texture = new(device, 1, 1, DataFormat.B8G8R8A8Unorm, [32, 64, 192, 255]);
        using RenderTarget2D target = new(device, 16, 16, DataFormat.R8G8B8A8Srgb);
        using (RenderFrame frame = renderer.BeginFrame(16, 16))
        using (RenderPass pass = frame.BeginPass(target, ClearColor.Transparent))
            pass.CreateCanvas().Sprite(texture, Vector2.Zero, new Vector2(16, 8), Color.White);

        graphics.ResizeBackbuffer(16, 16);
        Assert.ThrowsExactly<SalixBackendException>(() => texture.UpdateData([255, 0, 0]));
        texture.UpdateData([255, 0, 0, 255]);
        using (RenderFrame frame = renderer.BeginFrame(16, 16))
        using (RenderPass pass = frame.BeginPass(frame.Output, OffscreenDraw.Black))
        {
            Canvas2D canvas = pass.CreateCanvas();
            canvas.Sprite(target.Color, Vector2.Zero);
            canvas.Sprite(texture, new Vector2(0, 8), new Vector2(16, 8), Color.White);
        }

        byte[] pixels = device.CaptureBackbuffer(16, 16);
        OffscreenDraw.Pixel(pixels, 16, 1, 1, (192, 64, 32, 255), 2);
        OffscreenDraw.Pixel(pixels, 16, 1, 14, (0, 0, 255, 255));
        graphics.Present(VerticalSyncMode.Off);
    }

    [TestMethod]
    public void Resolve_UsesSupportedRenderbufferCountsAndPreservesOtherDrawBuffers()
    {
        using EglTestWindow window = new();
        using OpenGLES30GraphicsBackend graphics = new();
        RenderingDevice device = graphics.Initialize(window, new GraphicsOptions { UseSrgbBackbuffer = false });
        using Texture2D guard = OffscreenDraw.Attachment(device, 8, 8);
        using Texture2D color = OffscreenDraw.Attachment(device, 8, 8);
        using Framebuffer destination = new(device, [guard, color]);
        int resolved = 0;
        foreach (TextureSamples samples in new[] { TextureSamples.Samples2, TextureSamples.Samples4, TextureSamples.Samples8 })
        {
            TextureFormat format = TextureFormat.ColorAttachment(8, 8, DataFormat.R8G8B8A8Unorm, samples);
            if (!device.GetTextureSupport(format).CanResolveColor)
            {
                Assert.ThrowsExactly<SalixBackendException>(() => new Texture2D(device, format));
                continue;
            }
            using Texture2D sourceColor = new(device, format);
            using Framebuffer source = new(device, [sourceColor]);
            OffscreenDraw.Begin(device, destination, [new ClearColor(1, 0, 0, 1), OffscreenDraw.Black]);
            device.DrawListEnd();
            long list = OffscreenDraw.Begin(device, source, [new ClearColor(0, 1, 0, 1)]);
            device.DrawListSetScissor(list, 0, 0, 1, 1);
            device.DrawListEnd();
            source.ResolveColorTo(destination, destinationColorAttachmentIndex: 1);
            OffscreenDraw.Pixel(destination.ReadColor(0), 8, 5, 6, (255, 0, 0, 255));
            OffscreenDraw.Pixel(destination.ReadColor(1), 8, 5, 6, (0, 255, 0, 255));
            resolved++;
        }
        Assert.IsGreaterThan(0, resolved);
    }
}
