namespace Salix.Tests.Graphics;

[TestClass]
[GraphicsEnvironment]
public sealed class OffscreenFeatureInteractionTests
{
    [TestMethod]
    [DynamicData(nameof(BackendCases.All), typeof(BackendCases))]
    public void MultisampledStencilMask_ResolvesTexturedCoverageAndCanBeSampledInAnotherPass(string backend)
    {
        const int width = 30;
        const int height = 18;
        const TextureSamples samples = TextureSamples.Samples4;
        const DataFormat format = DataFormat.R8G8B8A8Unorm;
        using BackendSession session = BackendSession.Start(backend, 64, 64);
        RenderingDevice device = session.Device;
        using Texture2D pattern = new(device, 3, 3, format, GeneratePattern());
        using Texture2D multisampled = new(device, TextureFormat.ColorAttachment(width, height, format, samples));
        using Texture2D stencil = new(device, TextureFormat.DepthStencil(width, height, samples: samples));
        using Texture2D resolved = new(device, width, height, format,
            usage: TextureUsageBits.ColorAttachment | TextureUsageBits.Sampling);
        using Texture2D sampled = new(device, TextureFormat.ColorAttachment(width, height, format));
        using Framebuffer source = new(device, [multisampled, stencil]);
        using Framebuffer resolveTarget = new(device, [resolved]);
        using Framebuffer sampleTarget = new(device, [sampled]);
        using OffscreenDraw mask = new(device);
        StencilFaceState replace = new(CompareOperator.Always, PassOperation: StencilOperation.Replace);
        StencilFaceState equal = new(CompareOperator.Equal);
        RenderPipeline writeMask = mask.Pipeline(source, Stencil(replace), samples);
        VertexArray triangle = mask.Vertices([-0.8f, 0.8f, 0.5f, 0.8f, 0.6f, 0.5f, -0.6f, -0.8f, 0.5f]);
        using var drawPattern = new TextureSamplingTests.TextureQuad(device, pattern, source.Format, samples, Stencil(equal));
        using var drawResolved = new TextureSamplingTests.TextureQuad(device, resolved, sampleTarget.Format);

        // Write the stencil, then clear only color in a separate list so the mask draw cannot fake the textured result.
        long list = OffscreenDraw.Begin(device, source, [OffscreenDraw.Black], InitialAction.Clear);
        device.DrawListSetStencilReference(list, 3);
        mask.Draw(list, writeMask, triangle, width, height);
        device.DrawListEnd();
        list = OffscreenDraw.Begin(device, source, [OffscreenDraw.Black], InitialAction.Keep);
        device.DrawListSetStencilReference(list, 3);
        drawPattern.DrawQuad(device, list, width, height);
        device.DrawListEnd();
        source.ResolveColorTo(resolveTarget);

        AssertPattern(resolveTarget.ReadColor(), width);

        list = OffscreenDraw.Begin(device, sampleTarget, [new ClearColor(1, 0, 1, 1)]);
        drawResolved.DrawQuad(device, list, width, height);
        device.DrawListEnd();
        AssertPattern(sampleTarget.ReadColor(), width);
    }

    [TestMethod]
    [DynamicData(nameof(BackendCases.SampleCounts), typeof(BackendCases))]
    public void DepthStencilPrepass_SharesDepthAndStencilAcrossFramebufferSwitches(string backend, TextureSamples samples)
    {
        const int width = 19;
        const int height = 13;
        using BackendSession session = BackendSession.Start(backend, 64, 64);
        RenderingDevice device = session.Device;
        using Texture2D depthStencil = OffscreenDraw.Attachment(device, width, height, DataFormat.Depth24Stencil8, samples);
        using Texture2D color = OffscreenDraw.Attachment(device, width, height, samples: samples);
        using Texture2D resolved = OffscreenDraw.Attachment(device, width, height);
        using Framebuffer prepass = new(device, [depthStencil]);
        using Framebuffer shaded = new(device, [depthStencil, color]);
        using Framebuffer output = new(device, [resolved]);
        using OffscreenDraw geometry = new(device);
        VertexArray occluder = geometry.Rectangle(-1, 1, -1, 1, z: 0.25f);
        VertexArray near = geometry.Rectangle(-1, 1, -1, 1, z: 0.125f);
        VertexArray far = geometry.Rectangle(-1, 1, -1, 1, z: 0.75f);
        RenderPipeline write = geometry.Pipeline(prepass,
            Stencil(new(CompareOperator.Always, PassOperation: StencilOperation.Replace)) with
            { EnableDepthTest = true, EnableDepthWrite = true }, samples, colorCount: 0);
        RenderPipeline test = geometry.Pipeline(shaded,
            Stencil(new(CompareOperator.Equal)) with { EnableDepthTest = true, StencilWriteMask = 0 }, samples);

        long list = OffscreenDraw.Begin(device, prepass, [], InitialAction.Clear);
        device.DrawListSetStencilReference(list, 7);
        device.DrawListSetViewport(list, 2, 1, 12, 8);
        device.DrawListSetScissor(list, 3, 2, 12, 9);
        device.DrawListBindRenderPipeline(list, write);
        device.DrawListBindVertexArray(list, occluder);
        device.DrawListDraw(list);
        device.DrawListEnd();

        // Keep both aspects of the shared attachment. The far draw fails depth in the marked rectangle
        // and fails stencil everywhere else. The near draw passes in the marked rectangle only.
        list = OffscreenDraw.Begin(device, shaded, [OffscreenDraw.Black], InitialAction.Keep);
        device.DrawListSetStencilReference(list, 7);
        geometry.Draw(list, test, far, width, height);
        device.DrawListSetScissor(list, 0, 0, 9, height);
        geometry.Draw(list, test, near, width, height);
        device.DrawListEnd();
        AssertOutput((x, y) => x is >= 3 and < 9 && y is >= 2 and < 9);

        // Clear through the depth-only framebuffer after a scissored pass with depth/stencil writes disabled.
        OffscreenDraw.Begin(device, prepass, [], InitialAction.Clear, clearStencil: 9);
        device.DrawListEnd();
        list = OffscreenDraw.Begin(device, shaded, [OffscreenDraw.Black], InitialAction.Keep);
        device.DrawListSetStencilReference(list, 9);
        geometry.Draw(list, test, far, width, height);
        device.DrawListEnd();
        AssertOutput((_, _) => true);

        void AssertOutput(Func<int, int, bool> isWhite)
        {
            byte[] pixels;
            if (samples == TextureSamples.Samples1)
            {
                pixels = shaded.ReadColor();
            }
            else
            {
                shaded.ResolveColorTo(output);
                pixels = output.ReadColor();
            }

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    OffscreenDraw.Pixel(pixels, width, x, y, isWhite(x, y) ? (255, 255, 255, 255) : (0, 0, 0, 255));
                }
            }
        }
    }

    [TestMethod]
    [DynamicData(nameof(BackendCases.RgbaFormats), typeof(BackendCases))]
    public void ResolveColorTo_ReusesPreviouslySampledTextureThenPreservesItOnPartialRedraw(string backend, DataFormat format)
    {
        const int size = 16;
        const TextureSamples samples = TextureSamples.Samples4;
        using BackendSession session = BackendSession.Start(backend, 64, 64);
        RenderingDevice device = session.Device;
        byte[] texels = new byte[size * size * 4];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                int offset = (y * size + x) * 4;
                texels[offset] = y < 5 ? (byte)255 : (byte)0;
                texels[offset + 1] = x >= 8 ? (byte)255 : (byte)0;
                texels[offset + 3] = 255;
            }
        }
        using Texture2D resolved = new(device, size, size, format, texels,
            usage: TextureUsageBits.ColorAttachment | TextureUsageBits.Sampling);
        using Texture2D multisampled = OffscreenDraw.Attachment(device, size, size, format, samples);
        using Framebuffer source = new(device, [multisampled]);
        using Framebuffer target = new(device, [resolved]);
        using OffscreenDraw geometry = new(device);
        VertexArray full = geometry.Rectangle(-1, 1, -1, 1);
        RenderPipeline writeSource = geometry.Pipeline(source, samples: samples);
        RenderPipeline writeTarget = geometry.Pipeline(target);
        using var sampleTarget = new TextureSamplingTests.TextureQuad(device, resolved);

        RenderedImage screen = SampleOnScreen();
        AssertImage(screen.Pixels, screen.Width, (x, y) => (y < 5 ? 255 : 0, x >= 8 ? 255 : 0, 0, 255));

        long list = OffscreenDraw.Begin(device, source, [new ClearColor(0, 0, 1, 1)]);
        device.DrawListSetScissor(list, 1, 2, 5, 6);
        geometry.Draw(list, writeSource, full, size, size);
        device.DrawListEnd();
        // Resolve must cover the entire destination even though the preceding draw was scissored.
        source.ResolveColorTo(target);
        screen = SampleOnScreen();
        AssertImage(screen.Pixels, screen.Width,
            (x, y) => x is >= 1 and < 6 && y is >= 2 and < 8 ? (255, 255, 255, 255) : (0, 0, 255, 255));

        list = device.DrawListBegin(target, InitialAction.Keep, FinalAction.Read,
            InitialAction.Discard, FinalAction.Discard, []);
        device.DrawListSetScissor(list, 9, 8, 5, 4);
        geometry.Draw(list, writeTarget, full, size, size);
        device.DrawListEnd();
        AssertImage(target.ReadColor(), size, ExpectedAfterRedraw);
        screen = SampleOnScreen();
        AssertImage(screen.Pixels, screen.Width, ExpectedAfterRedraw);

        // Use a 1:1 viewport independently of the hidden window's actual client size.
        RenderedImage SampleOnScreen()
        {
            long pass = device.DrawListBeginForScreen(clearColor: OffscreenDraw.Black);
            sampleTarget.DrawQuad(device, pass, size, size);
            device.DrawListEnd();
            return session.Capture();
        }

        static (int, int, int, int) ExpectedAfterRedraw(int x, int y)
            => (x is >= 1 and < 6 && y is >= 2 and < 8) || (x is >= 9 and < 14 && y is >= 8 and < 12)
                ? (255, 255, 255, 255) : (0, 0, 255, 255);

        static void AssertImage(byte[] pixels, int stride, Func<int, int, (int, int, int, int)> expected)
        {
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    OffscreenDraw.Pixel(pixels, stride, x, y, expected(x, y));
                }
            }
        }
    }

    [TestMethod]
    [DynamicData(nameof(BackendCases.SampleCounts), typeof(BackendCases))]
    public void AlphaDiscard_LeavesDepthAndStencilUnchangedForLaterDraws(string backend, TextureSamples samples)
    {
        const int size = 16;
        using BackendSession session = BackendSession.Start(backend, 64, 64);
        RenderingDevice device = session.Device;
        using Texture2D mask = new(device, 2, 2, DataFormat.R8G8B8A8Unorm,
            [255, 0, 0, 0, 255, 0, 0, 255, 255, 0, 0, 255, 255, 0, 0, 0]);
        using Texture2D color = OffscreenDraw.Attachment(device, size, size, samples: samples);
        using Texture2D depth = OffscreenDraw.Attachment(device, size, size, DataFormat.Depth24Stencil8, samples);
        using Framebuffer target = new(device, [color, depth]);
        using Texture2D resolved = OffscreenDraw.Attachment(device, size, size);
        using Framebuffer output = new(device, [resolved]);
        using var write = new TextureSamplingTests.TextureQuad(device, mask, target.Format, samples,
            Stencil(new(CompareOperator.Always, PassOperation: StencilOperation.Replace)) with
            { EnableDepthTest = true, EnableDepthWrite = true }, AlphaDiscardFragment);
        using OffscreenDraw geometry = new(device);
        VertexArray farther = geometry.Rectangle(-1, 1, -1, 1, z: 0.75f);
        RenderPipeline probeDepth = geometry.Pipeline(target, new(EnableDepthTest: true, EnableDepthWrite: false), samples);
        RenderPipeline probeStencil = geometry.Pipeline(target, Stencil(new(CompareOperator.Equal)), samples);

        long pass = OffscreenDraw.Begin(device, target, [OffscreenDraw.Black], InitialAction.Clear);
        device.DrawListSetStencilReference(pass, 7);
        write.DrawQuad(device, pass, size, size);
        device.DrawListEnd();
        AssertPatternColors((255, 0, 0, 255), (0, 0, 0, 255));

        pass = OffscreenDraw.Begin(device, target, [OffscreenDraw.Black], InitialAction.Keep);
        geometry.Draw(pass, probeDepth, farther, size, size);
        device.DrawListEnd();
        AssertPatternColors((0, 0, 0, 255), (255, 255, 255, 255));

        pass = OffscreenDraw.Begin(device, target, [OffscreenDraw.Black], InitialAction.Keep);
        device.DrawListSetStencilReference(pass, 7);
        geometry.Draw(pass, probeStencil, farther, size, size);
        device.DrawListEnd();
        AssertPatternColors((255, 255, 255, 255), (0, 0, 0, 255));

        void AssertPatternColors((int, int, int, int) opaque, (int, int, int, int) transparent)
        {
            if (samples != TextureSamples.Samples1)
            {
                target.ResolveColorTo(output);
            }
            byte[] pixels = (samples == TextureSamples.Samples1 ? target : output).ReadColor();
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    OffscreenDraw.Pixel(pixels, size, x, y, (x < 8) != (y < 8) ? opaque : transparent);
                }
            }
        }
    }

    private static readonly ShaderSource AlphaDiscardFragment = new(

        """
        Texture2D tex : register(t0);
        SamplerState texSampler : register(s0);
        float4 main(float4 position : SV_Position, float2 uv : TEXCOORD0) : SV_Target
        {
            float4 color = tex.Sample(texSampler, uv);
            clip(color.a - 0.5);
            return color;
        }
        """);

    private static PipelineDepthStencilState Stencil(StencilFaceState face)
        => new(EnableDepthTest: false, EnableDepthWrite: false, EnableStencilTest: true, FrontStencil: face, BackStencil: face);

    private static void AssertPattern(byte[] pixels, int width)
    {
        OffscreenDraw.Pixel(pixels, width, 6, 4, (32, 24, 210, 255));
        OffscreenDraw.Pixel(pixels, width, 14, 5, (128, 24, 167, 255));
        OffscreenDraw.Pixel(pixels, width, 6, 9, (32, 64, 191, 255));
        OffscreenDraw.Pixel(pixels, width, 26, 15, (0, 0, 0, 255));

        int partial = 0;
        // The triangle crosses this patch away from any texel boundary. Covered samples have one known color.
        for (int y = 7; y <= 10; y++)
        {
            for (int x = 12; x <= 17; x++)
            {
                int offset = (y * width + x) * 4;
                if (pixels[offset] is > 0 and < 128)
                {
                    partial++;
                    Assert.AreEqual(pixels[offset] * 148.0 / 128, pixels[offset + 2], 1);
                    Assert.AreEqual(pixels[offset], pixels[offset + 1] * 2, 1);
                    Assert.AreEqual(255, (int)pixels[offset + 3]);
                }
            }
        }
        Assert.IsGreaterThan(0, partial, "The diagonal stencil edge must resolve partially covered samples.");
    }

    // CPU-generated asymmetric 3×3 texture. No image captured from either renderer participates in the oracle.
    private static byte[] GeneratePattern()
    {
        byte[] texels = new byte[3 * 3 * 4];
        for (int y = 0; y < 3; y++)
        {
            for (int x = 0; x < 3; x++)
            {
                int offset = (y * 3 + x) * 4;
                texels[offset] = (byte)(32 + 96 * x);
                texels[offset + 1] = (byte)(24 + 40 * y);
                texels[offset + 2] = (byte)(210 - 43 * x - 19 * y);
                texels[offset + 3] = 255;
            }
        }
        return texels;
    }
}
