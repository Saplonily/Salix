using System.Runtime.InteropServices;

namespace Salix.Tests.Graphics;

[TestClass]
[GraphicsEnvironment]
public sealed partial class TextureSamplingTests
{
    private const int ScreenSize = 64;

    [TestMethod]
    [DynamicData(nameof(BackendCases.TextureFormats), typeof(BackendCases))]
    public void TextureSampling_UsesDeclaredFormatForInitialPixelsAndUpdates(string backend, DataFormat format)
    {
        // A three-texel row exposes incorrect row alignment for the one- and two-channel byte formats.
        (byte[] first, byte[] second, (int, int, int) expectedFirst, (int, int, int) expectedSecond) = format switch
        {
            DataFormat.R8Unorm => (new byte[] { 128 }, [0], (188, 0, 0), (0, 0, 0)),
            DataFormat.R8G8Unorm => (new byte[] { 128, 0 }, [0, 128], (188, 0, 0), (0, 188, 0)),
            DataFormat.R8G8B8A8Unorm => (new byte[] { 128, 0, 255, 255 }, [0, 128, 0, 255], (188, 0, 255), (0, 188, 0)),
            DataFormat.R8G8B8A8Srgb => (new byte[] { 128, 0, 255, 255 }, [0, 128, 0, 255], (128, 0, 255), (0, 128, 0)),
            DataFormat.B8G8R8A8Srgb => (new byte[] { 255, 0, 128, 255 }, [128, 0, 0, 255], (128, 0, 255), (0, 0, 128)),
            DataFormat.R32Float => (BitConverter.GetBytes(0.5f), BitConverter.GetBytes(0.25f), (188, 0, 0), (137, 0, 0)),
            _ => throw new ArgumentOutOfRangeException(nameof(format))
        };
        using BackendSession session = BackendSession.Start(backend, ScreenSize, ScreenSize);
        using Texture2D texture = new(session.Device, 3, 2, format, TwoRows(first, second));
        using TextureQuad scene = new(session.Device, texture);

        RenderedImage initial = session.RenderAndCapture(scene);
        AssertRowColor(initial, 1, expectedFirst, $"{backend}/{format} initial top row");
        AssertRowColor(initial, 3, expectedSecond, $"{backend}/{format} initial bottom row");

        texture.UpdateData(TwoRows(second, first));
        RenderedImage updated = session.RenderAndCapture(scene);
        AssertRowColor(updated, 1, expectedSecond, $"{backend}/{format} updated top row");
        AssertRowColor(updated, 3, expectedFirst, $"{backend}/{format} updated bottom row");
    }

    [TestMethod]
    [DynamicData(nameof(BackendCases.All), typeof(BackendCases))]
    public void OffscreenColorAttachment_CanBeRenderedThenSampled(string backend)
    {
        using BackendSession session = BackendSession.Start(backend, ScreenSize, ScreenSize);
        RenderingDevice device = session.Device;
        using Texture2D source = new(device, 1, 1, DataFormat.R8G8B8A8Unorm, [255, 0, 0, 255]);
        using Texture2D target = new(device, 16, 8, DataFormat.R8G8B8A8Unorm,
            usage: TextureUsageBits.ColorAttachment | TextureUsageBits.Sampling);
        using Framebuffer framebuffer = new(device, [target]);
        using TextureQuad firstPass = new(device, source, framebuffer.Format);
        using TextureQuad secondPass = new(device, target);

        long pass = device.DrawListBegin(framebuffer, InitialAction.Clear, FinalAction.Read,
            InitialAction.Discard, FinalAction.Discard, [new ClearColor(0, 0, 1, 1)]);
        firstPass.DrawQuad(device, pass, target.Width / 2, target.Height);
        device.DrawListEnd();

        RenderedImage image = session.RenderAndCapture(secondPass);
        PixelAssert.Matches(image, image.Width / 4, image.Height / 2, 255, 0, 0, $"{backend} offscreen draw");
        PixelAssert.Matches(image, image.Width * 3 / 4, image.Height / 2, 0, 0, 255, $"{backend} offscreen clear");
    }

    private static byte[] TwoRows(byte[] top, byte[] bottom) => [.. top, .. top, .. top, .. bottom, .. bottom, .. bottom];

    private static void AssertRowColor(RenderedImage image, int quarter, (int R, int G, int B) color, string description)
        => PixelAssert.Matches(image, image.Width / 2, image.Height * quarter / 4, color.R, color.G, color.B, description);

}
