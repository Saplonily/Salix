using System.Runtime.InteropServices;
using System.Text;

namespace Salix.Tests.Graphics;

[TestClass]
[GraphicsEnvironment]
public sealed class OffscreenFramebufferTests
{
    [TestMethod]
    [DynamicData(nameof(BackendCases.All), typeof(BackendCases))]
    public void ReadColor_ReturnsTightTopFirstRgbaRowsForEachAttachment(string backend)
    {
        const int width = 7;
        const int height = 5;
        using BackendSession session = BackendSession.Start(backend, 64, 64);
        RenderingDevice device = session.Device;
        using Texture2D linear = OffscreenDraw.Attachment(device, width, height);
        using Texture2D depth = OffscreenDraw.Attachment(device, width, height, DataFormat.Depth24Stencil8);
        using Texture2D bgra = OffscreenDraw.Attachment(device, width, height, DataFormat.B8G8R8A8Unorm);
        using Framebuffer framebuffer = new(device, [linear, depth, bgra]);
        using OffscreenDraw geometry = new(device, FragmentTwoColors);
        VertexArray top = geometry.Rectangle(-1, 1, 0.2f, 1);
        RenderPipeline pipeline = geometry.Pipeline(framebuffer, colorCount: 2);

        long list = OffscreenDraw.Begin(device, framebuffer, [new ClearColor(0, 0, 1, 1), new ClearColor(1, 0, 0, 0)]);
        try
        {
            geometry.Draw(list, pipeline, top, width, height);
        }
        finally
        {
            device.DrawListEnd();
        }

        byte[] first = framebuffer.ReadColor();
        byte[] second = framebuffer.ReadColor(1);
        Assert.AreEqual(width * height * 4, first.Length);
        Assert.AreEqual(width * height * 4, second.Length);
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                OffscreenDraw.Pixel(first, width, x, y, y < 2 ? (255, 64, 0, 128) : (0, 0, 255, 255), tolerance: 1);
                OffscreenDraw.Pixel(second, width, x, y, y < 2 ? (0, 128, 255, 64) : (255, 0, 0, 0), tolerance: 1);
            }
        }
    }

    [TestMethod]
    [DynamicData(nameof(BackendCases.SrgbFormats), typeof(BackendCases))]
    public void ReadColor_PreservesStoredSrgbBytesAndLinearAlpha(string backend, DataFormat format)
    {
        using BackendSession session = BackendSession.Start(backend, 64, 64);
        RenderingDevice device = session.Device;
        using Texture2D color = OffscreenDraw.Attachment(device, 13, 9, format);
        using Framebuffer framebuffer = new(device, [color]);
        using OffscreenDraw geometry = new(device, FragmentSrgbColor);
        VertexArray full = geometry.Rectangle(-1, 1, -1, 1);
        RenderPipeline pipeline = geometry.Pipeline(framebuffer);

        long list = OffscreenDraw.Begin(device, framebuffer, [OffscreenDraw.Black]);
        try
        {
            geometry.Draw(list, pipeline, full, color.Width, color.Height);
        }
        finally
        {
            device.DrawListEnd();
        }

        OffscreenDraw.Pixel(framebuffer.ReadColor(), color.Width, 6, 4, (137, 188, 225, 64), tolerance: 1);
    }

    [TestMethod]
    [DynamicData(nameof(BackendCases.All), typeof(BackendCases))]
    public void ResolveColorTo_AveragesGeometryCoverageAndTouchesOnlyTheSelectedAttachment(string backend)
    {
        const int size = 32;
        using BackendSession session = BackendSession.Start(backend, 64, 64);
        RenderingDevice device = session.Device;
        using Texture2D sourceGuard = OffscreenDraw.Attachment(device, size, size, samples: TextureSamples.Samples4);
        using Texture2D sourceColor = OffscreenDraw.Attachment(device, size, size, samples: TextureSamples.Samples4);
        using Texture2D destinationGuard = OffscreenDraw.Attachment(device, size, size);
        using Texture2D destinationColor = OffscreenDraw.Attachment(device, size, size);
        using Framebuffer source = new(device, [sourceGuard, sourceColor]);
        using Framebuffer destination = new(device, [destinationColor, destinationGuard]);
        using OffscreenDraw geometry = new(device, FragmentResolveColors);
        VertexArray triangle = geometry.Vertices([-0.75f, 0.75f, 0.5f, 0.76f, 0.49f, 0.5f, -0.73f, -0.76f, 0.5f]);
        RenderPipeline pipeline = geometry.Pipeline(source, samples: TextureSamples.Samples4, colorCount: 2);

        OffscreenDraw.Begin(device, destination, [new ClearColor(0, 0, 1, 1), new ClearColor(0, 1, 0, 1)]);
        device.DrawListEnd();
        long list = OffscreenDraw.Begin(device, source, [new ClearColor(1, 0, 0, 1), OffscreenDraw.Black]);
        try
        {
            geometry.Draw(list, pipeline, triangle, size, size);
        }
        finally
        {
            device.DrawListEnd();
        }

        source.ResolveColorTo(destination, sourceColorAttachmentIndex: 1, destinationColorAttachmentIndex: 0);

        byte[] pixels = destination.ReadColor();
        OffscreenDraw.Pixel(pixels, size, 8, 8, (255, 255, 255, 255));
        OffscreenDraw.Pixel(pixels, size, 26, 26, (0, 0, 0, 255));
        OffscreenDraw.Pixel(pixels, size, 8, 26, (0, 0, 0, 255));
        OffscreenDraw.Pixel(destination.ReadColor(1), size, 8, 8, (0, 255, 0, 255));

        // Along the slanted hypotenuse, some pixels must contain both covered and uncovered samples.
        // Do not assume a particular hardware sample pattern or the precise fractional coverage of one pixel.
        int partialPixels = 0;
        for (int y = 10; y <= 24; y++)
        {
            for (int x = 7; x <= 24; x++)
            {
                int i = ((y * size) + x) * 4;
                if (pixels[i] is > 0 and < 255)
                {
                    partialPixels++;
                    Assert.AreEqual(pixels[i], pixels[i + 1]);
                    Assert.AreEqual(pixels[i], pixels[i + 2]);
                    Assert.AreEqual((byte)255, pixels[i + 3]);
                }
            }
        }

        Assert.IsGreaterThan(0, partialPixels, $"{backend}: the resolved triangle had no partially covered edge pixels.");

        source.ResolveColorTo(destination, sourceColorAttachmentIndex: 0, destinationColorAttachmentIndex: 1);
        OffscreenDraw.Pixel(destination.ReadColor(1), size, 8, 8, (255, 0, 0, 255));
        CollectionAssert.AreEqual(pixels, destination.ReadColor());

        RenderPipeline destinationPipeline = geometry.Pipeline(destination, colorCount: 2);
        list = OffscreenDraw.Begin(device, destination, [OffscreenDraw.Black, OffscreenDraw.Black]);
        try
        {
            geometry.Draw(list, destinationPipeline, triangle, size, size);
        }
        finally
        {
            device.DrawListEnd();
        }

        OffscreenDraw.Pixel(destination.ReadColor(), size, 8, 8, (255, 0, 0, 255));
        OffscreenDraw.Pixel(destination.ReadColor(1), size, 8, 8, (255, 255, 255, 255));
    }

    [TestMethod]
    [DynamicData(nameof(BackendCases.All), typeof(BackendCases))]
    public void ReadColor_SelectsTheRequestedFramebufferRatherThanTheLastDrawTarget(string backend)
    {
        using BackendSession session = BackendSession.Start(backend, 64, 64);
        RenderingDevice device = session.Device;
        using Texture2D wideColor = OffscreenDraw.Attachment(device, 11, 3);
        using Texture2D tallColor = OffscreenDraw.Attachment(device, 3, 7);
        using Framebuffer wide = new(device, [wideColor]);
        using Framebuffer tall = new(device, [tallColor]);

        OffscreenDraw.Begin(device, wide, [new ClearColor(1, 0, 0, 1)]);
        device.DrawListEnd();
        OffscreenDraw.Begin(device, tall, [new ClearColor(0, 0, 1, 0)]);
        device.DrawListEnd();

        byte[] widePixels = wide.ReadColor();
        byte[] tallPixels = tall.ReadColor();
        Assert.AreEqual(11 * 3 * 4, widePixels.Length);
        Assert.AreEqual(3 * 7 * 4, tallPixels.Length);
        OffscreenDraw.Pixel(widePixels, wideColor.Width, 10, 2, (255, 0, 0, 255));
        OffscreenDraw.Pixel(tallPixels, tallColor.Width, 2, 6, (0, 0, 255, 0));
    }

    [TestMethod]
    [DynamicData(nameof(BackendCases.All), typeof(BackendCases))]
    public void CaptureBackbuffer_KeepsReadingTheScreenAfterAnOffscreenPass(string backend)
    {
        using BackendSession session = BackendSession.Start(backend, 64, 64);
        RenderingDevice device = session.Device;
        using Texture2D color = OffscreenDraw.Attachment(device, 64, 64);
        using Framebuffer framebuffer = new(device, [color]);

        device.DrawListBeginForScreen(clearColor: new ClearColor(1, 0, 0, 1));
        device.DrawListEnd();
        OffscreenDraw.Begin(device, framebuffer, [new ClearColor(0, 1, 0, 1)]);
        device.DrawListEnd();

        OffscreenDraw.Pixel(framebuffer.ReadColor(), 64, 20, 20, (0, 255, 0, 255));
        OffscreenDraw.Pixel(session.Capture().Pixels, 64, 20, 20, (255, 0, 0, 255));
    }

    [TestMethod]
    [DynamicData(nameof(BackendCases.All), typeof(BackendCases))]
    public void ReadColor_RejectsInvalidIndicesAndAnActiveDrawList(string backend)
    {
        using BackendSession session = BackendSession.Start(backend, 64, 64);
        RenderingDevice device = session.Device;
        using Texture2D color = OffscreenDraw.Attachment(device, 13, 9);
        using Framebuffer framebuffer = new(device, [color]);

        OffscreenDraw.Begin(device, framebuffer, [new ClearColor(1, 0, 1, 1)]);
        try
        {
            Assert.ThrowsExactly<InvalidOperationException>(() => framebuffer.ReadColor());
        }
        finally
        {
            device.DrawListEnd();
        }

        Assert.ThrowsExactly<SalixBackendException>(() => framebuffer.ReadColor(-1));
        Assert.ThrowsExactly<SalixBackendException>(() => framebuffer.ReadColor(1));
        OffscreenDraw.Pixel(framebuffer.ReadColor(), color.Width, 6, 4, (255, 0, 255, 255));
    }

    [TestMethod]
    [DynamicData(nameof(BackendCases.All), typeof(BackendCases))]
    public void ReadColor_RejectsNonRgba8ColorFormats(string backend)
    {
        using BackendSession session = BackendSession.Start(backend, 64, 64);
        RenderingDevice device = session.Device;
        using Texture2D color = OffscreenDraw.Attachment(device, 13, 9, DataFormat.R32Float);
        using Framebuffer framebuffer = new(device, [color]);
        OffscreenDraw.Begin(device, framebuffer, [OffscreenDraw.Black]);
        device.DrawListEnd();

        Assert.ThrowsExactly<SalixBackendException>(() => framebuffer.ReadColor());
    }

    [TestMethod]
    [DynamicData(nameof(BackendCases.All), typeof(BackendCases))]
    public void ReadColor_RejectsDepthStencilAttachments(string backend)
    {
        using BackendSession session = BackendSession.Start(backend, 64, 64);
        RenderingDevice device = session.Device;
        using Texture2D depth = OffscreenDraw.Attachment(device, 13, 9, DataFormat.Depth24Stencil8);
        using Framebuffer framebuffer = new(device, [depth]);
        OffscreenDraw.Begin(device, framebuffer, []);
        device.DrawListEnd();

        Assert.ThrowsExactly<SalixBackendException>(() => framebuffer.ReadColor());
    }

    [TestMethod]
    [DynamicData(nameof(BackendCases.All), typeof(BackendCases))]
    public void ResolveColorTo_RejectsInvalidPairsIndicesAndAnActiveDrawList(string backend)
    {
        using BackendSession session = BackendSession.Start(backend, 64, 64);
        RenderingDevice device = session.Device;
        using Texture2D multisampled = OffscreenDraw.Attachment(device, 13, 9, samples: TextureSamples.Samples4);
        using Texture2D single = OffscreenDraw.Attachment(device, 13, 9);
        using Texture2D otherSingle = OffscreenDraw.Attachment(device, 13, 9);
        using Texture2D otherMultisampled = OffscreenDraw.Attachment(device, 13, 9, samples: TextureSamples.Samples4);
        using Texture2D wrongSize = OffscreenDraw.Attachment(device, 12, 9);
        using Texture2D wrongFormat = OffscreenDraw.Attachment(device, 13, 9, DataFormat.R8G8B8A8Srgb);
        using Framebuffer source = new(device, [multisampled]);
        using Framebuffer destination = new(device, [single]);
        using Framebuffer singleSource = new(device, [otherSingle]);
        using Framebuffer multisampleDestination = new(device, [otherMultisampled]);
        using Framebuffer smallerDestination = new(device, [wrongSize]);
        using Framebuffer srgbDestination = new(device, [wrongFormat]);

        OffscreenDraw.Begin(device, source, [new ClearColor(0, 1, 0, 1)]);
        try
        {
            Assert.ThrowsExactly<InvalidOperationException>(() => source.ResolveColorTo(destination));
        }
        finally
        {
            device.DrawListEnd();
        }

        Assert.ThrowsExactly<SalixBackendException>(() => source.ReadColor());
        Assert.ThrowsExactly<SalixBackendException>(() => source.ResolveColorTo(destination, sourceColorAttachmentIndex: -1));
        Assert.ThrowsExactly<SalixBackendException>(() => source.ResolveColorTo(destination, destinationColorAttachmentIndex: 1));
        Assert.ThrowsExactly<SalixBackendException>(() => singleSource.ResolveColorTo(destination));
        Assert.ThrowsExactly<SalixBackendException>(() => source.ResolveColorTo(multisampleDestination));
        Assert.ThrowsExactly<SalixBackendException>(() => source.ResolveColorTo(smallerDestination));
        Assert.ThrowsExactly<SalixBackendException>(() => source.ResolveColorTo(srgbDestination));

        source.ResolveColorTo(destination);
        OffscreenDraw.Pixel(destination.ReadColor(), single.Width, 6, 4, (0, 255, 0, 255));
    }

    [TestMethod]
    [DynamicData(nameof(BackendCases.All), typeof(BackendCases))]
    public void FramebufferFormat_AllowsPipelineReuseAcrossTargetsButRejectsWrongAttachments(string backend)
    {
        using BackendSession session = BackendSession.Start(backend, 64, 64);
        RenderingDevice device = session.Device;
        using Texture2D small = OffscreenDraw.Attachment(device, 4, 4);
        using Texture2D large = OffscreenDraw.Attachment(device, 8, 8);
        using Framebuffer first = new(device, [small]);
        using Framebuffer second = new(device, [large]);
        using OffscreenDraw geometry = new(device);
        RenderPipeline pipeline = geometry.Pipeline(first);
        long list = OffscreenDraw.Begin(device, second, [OffscreenDraw.Black]);
        device.DrawListBindRenderPipeline(list, pipeline);
        device.DrawListEnd();

        FramebufferFormat srgb = new(new AttachmentFormat(DataFormat.R8G8B8A8Srgb));
        Assert.ThrowsExactly<SalixBackendException>(() => new Framebuffer(device, [large], srgb));
    }

    [TestMethod]
    [DynamicData(nameof(BackendCases.All), typeof(BackendCases))]
    public void FramebufferAndPipeline_RejectMismatchedSampleCounts(string backend)
    {
        using BackendSession session = BackendSession.Start(backend, 64, 64);
        RenderingDevice device = session.Device;
        using Texture2D multisampled = OffscreenDraw.Attachment(device, 13, 9, samples: TextureSamples.Samples4);
        using Texture2D single = OffscreenDraw.Attachment(device, 13, 9);
        using Framebuffer framebuffer = new(device, [multisampled]);
        using OffscreenDraw geometry = new(device);

        Assert.ThrowsExactly<SalixBackendException>(() =>
        {
            using Framebuffer invalid = new(device, [multisampled, single]);
        });
        Assert.ThrowsExactly<SalixBackendException>(() =>
        {
            using RenderPipeline invalid = geometry.Pipeline(framebuffer, samples: TextureSamples.Samples1);
        });
    }

    private static readonly ShaderSource FragmentTwoColors = new(

        """
        struct Colors { float4 first : SV_Target0; float4 second : SV_Target1; };
        Colors main()
        {
            Colors output;
            output.first = float4(1, 0.25, 0, 0.5);
            output.second = float4(0, 0.5, 1, 0.25);
            return output;
        }
        """);

    private static readonly ShaderSource FragmentSrgbColor = new(

        "float4 main() : SV_Target { return float4(0.25, 0.5, 0.75, 0.25); }");

    private static readonly ShaderSource FragmentResolveColors = new(

        """
        struct Colors { float4 first : SV_Target0; float4 second : SV_Target1; };
        Colors main()
        {
            Colors output;
            output.first = float4(1, 0, 0, 1);
            output.second = float4(1, 1, 1, 1);
            return output;
        }
        """);
}
