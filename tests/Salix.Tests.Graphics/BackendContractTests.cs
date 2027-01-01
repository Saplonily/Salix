using System.Text;

namespace Salix.Tests.Graphics;

/// <summary>
/// Backend contract tests that do not need a captured frame. Each boots a backend on a hidden window and asserts that a
/// misuse of the public API fails loudly instead of drawing a wrong frame, and that a reversible change to the resource
/// set leaves rendering untouched. They pin the error paths that the imaging scenes cannot reach.
/// </summary>
[TestClass]
[GraphicsEnvironment]
public sealed class BackendContractTests
{
    private const int Width = 64;
    private const int Height = 64;

    [TestMethod]
    [DynamicData(nameof(BackendCases.All), typeof(BackendCases))]
    public void GetTextureSupport_MatchesColorAndDepthOperations(string backendName)
    {
        using BackendSession session = BackendSession.Start(backendName, Width, Height);
        RenderingDevice device = session.Device;
        TextureFormat color = TextureFormat.ColorAttachment(Width, Height, DataFormat.R8G8B8A8Unorm);
        TextureFormat sampledColor = color with { Usage = color.Usage | TextureUsageBits.Sampling };
        TextureSupport destination = device.GetTextureSupport(sampledColor);
        Assert.IsTrue(destination.CanCreate && destination.CanFilterLinearly && destination.CanBlend);
        Assert.IsTrue(destination.CanReadColor);
        Assert.IsFalse(destination.CanResolveColor);
        Assert.IsFalse(device.GetTextureSupport(color with { Width = device.Capabilities.MaximumTexture2DSize + 1 }).CanCreate);

        TextureFormat depth = TextureFormat.DepthStencil(Width, Height);
        TextureSupport depthSupport = device.GetTextureSupport(depth);
        Assert.IsTrue(depthSupport.CanCreate);
        Assert.IsFalse(depthSupport.CanFilterLinearly || depthSupport.CanBlend || depthSupport.CanReadColor || depthSupport.CanResolveColor);
        using Texture2D target = new(device, sampledColor);
        using Texture2D depthTarget = new(device, depth);
        using Framebuffer framebuffer = new(device, [target, depthTarget]);

        Assert.IsFalse(device.GetTextureSupport(sampledColor with { Samples = TextureSamples.Samples4 }).CanCreate);
        foreach (TextureSamples samples in new[] { TextureSamples.Samples2, TextureSamples.Samples4, TextureSamples.Samples8 })
        {
            TextureFormat msaa = color with { Samples = samples };
            TextureSupport source = device.GetTextureSupport(msaa);
            Assert.IsFalse(source.CanReadColor || source.CanFilterLinearly);
            if (!source.CanCreate)
            {
                Assert.ThrowsExactly<SalixBackendException>(() => new Texture2D(device, msaa));
                continue;
            }

            using Texture2D multisampled = new(device, msaa);
            using Framebuffer sourceFramebuffer = new(device, [multisampled]);
            Assert.IsTrue(source.CanResolveColor);
            OffscreenDraw.Begin(device, sourceFramebuffer, [new ClearColor(1, 0, 0, 1)]);
            device.DrawListEnd();
            sourceFramebuffer.ResolveColorTo(framebuffer);
            OffscreenDraw.Pixel(framebuffer.ReadColor(), Width, 0, 0, (255, 0, 0, 255));
        }
    }

    [TestMethod]
    [DynamicData(nameof(BackendCases.All), typeof(BackendCases))]
    public void RepeatedDraws_AreDeterministic(string backendName)
    {
        // The same scene drawn twice into a freshly cleared back buffer must reproduce the frame exactly.
        using BackendSession session = BackendSession.Start(backendName, Width, Height);
        using QuadrantScene scene = QuadrantScene.Create(session.Device);

        RenderedImage first = session.RenderAndCapture(scene);
        RenderedImage second = session.RenderAndCapture(scene);

        Assert.AreEqual(
            0,
            ImageComparison.Compare(first, second, channelTolerance: 0).DifferingPixels,
            $"{backendName} produced a different frame on the second draw.");
    }

    [TestMethod]
    [DynamicData(nameof(BackendCases.All), typeof(BackendCases))]
    public void AdaptiveSync_AllowsPresentationAcrossResizeAndModeChanges(string backendName)
    {
        using BackendSession session = BackendSession.Start(backendName, Width, Height);
        using QuadrantScene scene = QuadrantScene.Create(session.Device);

        session.RenderAndPresent(scene, VerticalSyncMode.Adaptive);
        session.Resize(256, 256);
        session.RenderAndPresent(scene, VerticalSyncMode.On);
        session.RenderAndPresent(scene, VerticalSyncMode.Off);
        session.RenderAndPresent(scene, VerticalSyncMode.Adaptive);

        scene.AssertLayout(session.RenderAndCapture(scene));
    }

    [TestMethod]
    [DynamicData(nameof(BackendCases.All), typeof(BackendCases))]
    public void FrontFaceClockwise_SwapsWhichWindingSurvives(string backendName)
    {
        using BackendSession session = BackendSession.Start(backendName, Width, Height);
        using CullingScene scene = CullingScene.Create(session.Device);

        bool[] backCounterClockwise = CoveredPixels(session.RenderAndCapture(
            (device, width, height) => scene.Draw(device, width, height, PolygonCullMode.Back, PolygonFrontFace.CounterClockwise)));
        bool[] backClockwise = CoveredPixels(session.RenderAndCapture(
            (device, width, height) => scene.Draw(device, width, height, PolygonCullMode.Back, PolygonFrontFace.Clockwise)));

        // Flipping the front-face winding flips which triangle back-face culling keeps, so the two keep different
        // triangles while covering the same amount of pixels.
        int counterClockwiseCount = backCounterClockwise.Count(static covered => covered);
        int clockwiseCount = backClockwise.Count(static covered => covered);

        Assert.IsGreaterThan(0, counterClockwiseCount, $"{backendName} culled both windings with back-face culling.");
        Assert.AreEqual(counterClockwiseCount, clockwiseCount, $"{backendName} kept a different pixel count when the front face flipped.");

        for (int index = 0; index < backCounterClockwise.Length; index++)
        {
            Assert.IsFalse(
                backCounterClockwise[index] && backClockwise[index],
                $"{backendName} kept the same triangle for both front-face windings.");
        }
    }

    [TestMethod]
    [DynamicData(nameof(BackendCases.All), typeof(BackendCases))]
    public void ShaderStageMismatch_Throws(string backendName)
    {
        using BackendSession session = BackendSession.Start(backendName, Width, Height);
        RenderingDevice device = session.Device;

        ShaderFormat format = device.Capabilities.ShaderFormat!.Value;
        (string vertex, string fragment) = format switch
        {
            ShaderFormat.Hlsl50 => (
                "float4 main(uint id : SV_VertexID) : SV_Position { return float4(id, 0, 0, 1); }",
                "float4 main(float4 p : SV_Position) : SV_Target { if (p.x < 0) discard; return p; }"),
            ShaderFormat.Glsl330 => (
                """
                #version 330
                uniform float salix_InternalTargetYSign;
                void main() { gl_Position = vec4(0.0, salix_InternalTargetYSign, 0.0, 1.0); }
                """,
                """
                #version 330
                out vec4 color;
                void main() { color = gl_FragCoord; }
                """),
            _ => throw new AssertFailedException($"Unexpected native shader format: {format}.")
        };

        Compile(vertex, fragment);
        Assert.ThrowsExactly<SalixBackendException>(() => Compile(fragment, fragment));
        Assert.ThrowsExactly<SalixBackendException>(() => Compile(vertex, vertex));

        void Compile(string vs, string ps)
        {
            ShaderProgramCode code = new(format, Encoding.UTF8.GetBytes(vs), Encoding.UTF8.GetBytes(ps));
            using ShaderProgram program = new(device, code);
        }
    }

    [TestMethod]
    [DynamicData(nameof(BackendCases.All), typeof(BackendCases))]
    public void UniformSetIndexMismatch_ThrowsWhenBound(string backendName)
    {
        using BackendSession session = BackendSession.Start(backendName, Width, Height);
        RenderingDevice device = session.Device;

        using ShaderProgram program = TestShaders.Load(device, new ShaderSource(VertexHlsl), new ShaderSource(FragmentHlsl));
        using UniformSet set = new(device, [], program, setIndex: 0);

        long list = device.DrawListBeginForScreen(0, new ClearColor(0.0f, 0.0f, 0.0f, 1.0f));
        try
        {
            Assert.ThrowsExactly<InvalidOperationException>(() => device.DrawListBindUniformSet(list, set, setIndex: 1));
        }
        finally
        {
            device.DrawListEnd();
        }
    }

    [TestMethod]
    [DynamicData(nameof(BackendCases.All), typeof(BackendCases))]
    public void NestedScreenDrawList_IsRejectedWithoutInvalidatingTheActiveTarget(string backendName)
    {
        using BackendSession session = BackendSession.Start(backendName, Width, Height);
        RenderingDevice device = session.Device;
        using Texture2D color = new(device, TextureFormat.ColorAttachment(Width, Height));
        using Framebuffer target = new(device, [color]);
        long list = OffscreenDraw.Begin(device, target, [OffscreenDraw.Black]);
        Assert.ThrowsExactly<InvalidOperationException>(() => device.DrawListBeginForScreen());
        device.DrawListSetViewport(list, 0, 0, Width, Height);
        device.DrawListEnd();
    }

    [TestMethod]
    [DynamicData(nameof(BackendCases.All), typeof(BackendCases))]
    public void RecordingIntoAStaleDrawList_Throws(string backendName)
    {
        using BackendSession session = BackendSession.Start(backendName, Width, Height);
        RenderingDevice device = session.Device;

        using Texture2D color = OffscreenDraw.Attachment(device, Width, Height);
        using Framebuffer target = new(device, [color]);
        using OffscreenDraw geometry = new(device);
        RenderPipeline pipeline = geometry.Pipeline(target);
        long stale = OffscreenDraw.Begin(device, target, [OffscreenDraw.Black]);
        device.DrawListEnd();

        Assert.ThrowsExactly<InvalidOperationException>(() => device.DrawListBindRenderPipeline(stale, pipeline));
    }

    [TestMethod]
    [DynamicData(nameof(BackendCases.All), typeof(BackendCases))]
    public void ReleasingAResourceThatOutlivedItsUse_DoesNotCorruptLaterFrames(string backendName)
    {
        using BackendSession session = BackendSession.Start(backendName, Width, Height);
        using QuadrantScene reference = QuadrantScene.Create(session.Device);
        RenderedImage expected = session.RenderAndCapture(reference);

        // Draw a throwaway scene, release all of its resources while the device stays alive, then draw the reference
        // scene again: freed handles must not alias any resource the reference scene still uses.
        using (QuadrantScene temporary = QuadrantScene.Create(session.Device))
        {
            session.RenderAndCapture(temporary);
        }

        RenderedImage actual = session.RenderAndCapture(reference);

        Assert.AreEqual(
            0,
            ImageComparison.Compare(expected, actual, channelTolerance: 0).DifferingPixels,
            $"{backendName} changed its output after another scene's resources were released.");
    }

    private const string VertexHlsl = """
        struct VertexInput { float2 position : POSITION0; };
        float4 main(VertexInput input) : SV_Position { return float4(input.position, 0.0, 1.0); }
        """;

    private const string FragmentHlsl = """
        float4 main(float4 position : SV_Position) : SV_Target { return float4(1.0, 1.0, 1.0, 1.0); }
        """;

    /// <summary>Marks every pixel that differs from the clear color sampled at the image corner.</summary>
    private static bool[] CoveredPixels(RenderedImage image)
    {
        var (clearRed, clearGreen, clearBlue, _) = image.GetPixel(0, 0);
        bool[] covered = new bool[image.Width * image.Height];

        for (int y = 0; y < image.Height; y++)
        {
            for (int x = 0; x < image.Width; x++)
            {
                var (red, green, blue, _) = image.GetPixel(x, y);
                covered[(y * image.Width) + x] =
                    Math.Abs(red - clearRed) > 8 ||
                    Math.Abs(green - clearGreen) > 8 ||
                    Math.Abs(blue - clearBlue) > 8;
            }
        }

        return covered;
    }
}
