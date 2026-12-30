namespace Salix.Tests.Graphics;

/// <summary>
/// Pins the canonical clip-space convention: NDC depth is [0, 1] on every backend, so one projection matrix works
/// everywhere. GL 3.3 clips natively at [-1, 1], so its backend remaps the vertex shader output.
/// </summary>
[TestClass]
[GraphicsEnvironment]
public sealed class NdcDepthTests
{
    private const int Width = 32;
    private const int Height = 16;

    [TestMethod]
    [DynamicData(nameof(BackendCases.All), typeof(BackendCases))]
    public void NdcDepth_IsZeroToOneRegardlessOfBackend(string backendName)
    {
        using BackendSession session = BackendSession.Start(backendName, 64, 64);
        RenderingDevice device = session.Device;
        using Texture2D color = OffscreenDraw.Attachment(device, Width, Height);
        using Framebuffer framebuffer = new(device, [color]);
        using OffscreenDraw geometry = new(device);
        VertexArray nearPlane = geometry.Rectangle(-1, -0.34f, -1, 1, z: 0.0f);
        VertexArray beforeNearPlane = geometry.Rectangle(-0.33f, 0.33f, -1, 1, z: -0.25f);
        VertexArray midRange = geometry.Rectangle(0.34f, 1, -1, 1, z: 0.5f);
        RenderPipeline pipeline = geometry.Pipeline(framebuffer);

        long list = OffscreenDraw.Begin(device, framebuffer, [OffscreenDraw.Black]);
        try
        {
            geometry.Draw(list, pipeline, nearPlane, Width, Height);
            geometry.Draw(list, pipeline, beforeNearPlane, Width, Height);
            geometry.Draw(list, pipeline, midRange, Width, Height);
        }
        finally
        {
            device.DrawListEnd();
        }

        byte[] pixels = framebuffer.ReadColor();
        OffscreenDraw.Pixel(pixels, Width, Width / 6, Height / 2, (255, 255, 255, 255),
            context: "z = 0 lies on the near plane and must be visible.");
        OffscreenDraw.Pixel(pixels, Width, Width / 2, Height / 2, (0, 0, 0, 255),
            context: "z = -0.25 is in front of the near plane and must be clipped.");
        OffscreenDraw.Pixel(pixels, Width, Width * 5 / 6, Height / 2, (255, 255, 255, 255),
            context: "z = 0.5 lies inside the canonical range and must be visible.");
    }
}
