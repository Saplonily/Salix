using System.Runtime.InteropServices;

namespace Salix.Tests.Graphics;

/// <summary>
/// Blend scene. A textured background carries eight full-width bands that all draw the same half-transparent color and
/// differ only in their color blend state: blending disabled, alpha, additive, double additive, multiply, subtract,
/// reverse subtract, and a destination-only fade. Each band is a visible sample of one blend configuration, so one
/// frame pins the factor and operation mapping of both backends.
/// </summary>
internal sealed class BlendScene : VisualScene
{
    public const string SceneName = "blend";

    private const int BandCount = 8;

    private static readonly PipelineColorBlendAttachment[] BlendAttachments =
    [
        new(EnableBlend: false),
        new(EnableBlend: true),
        new(EnableBlend: true, DestinationColorBlendFactor: BlendFactor.One, DestinationAlphaBlendFactor: BlendFactor.One),
        new(
            EnableBlend: true,
            SourceColorBlendFactor: BlendFactor.One,
            DestinationColorBlendFactor: BlendFactor.One,
            SourceAlphaBlendFactor: BlendFactor.One,
            DestinationAlphaBlendFactor: BlendFactor.One),
        new(
            EnableBlend: true,
            SourceColorBlendFactor: BlendFactor.DestinationColor,
            DestinationColorBlendFactor: BlendFactor.Zero,
            SourceAlphaBlendFactor: BlendFactor.DestinationAlpha,
            DestinationAlphaBlendFactor: BlendFactor.Zero),
        new(EnableBlend: true, ColorBlendOperation: BlendOperation.Subtract, AlphaBlendOperation: BlendOperation.Subtract),
        new(EnableBlend: true, ColorBlendOperation: BlendOperation.ReverseSubtract, AlphaBlendOperation: BlendOperation.ReverseSubtract),
        new(EnableBlend: true, SourceColorBlendFactor: BlendFactor.Zero, SourceAlphaBlendFactor: BlendFactor.Zero)
    ];

    private readonly RenderPipeline _backgroundPipeline;
    private readonly UniformSet _backgroundSet;
    private readonly VertexArray _backgroundVertexArray;
    private readonly IndexArray _backgroundIndexArray;
    private readonly (VertexArray VertexArray, RenderPipeline Pipeline)[] _bands;

    private BlendScene(RenderingDevice device)
    {
        Texture2D texture = Track(new Texture2D(device, 4, 4, DataFormat.R8G8B8A8Srgb, QuadrantScene.QuadrantPixels));
        Sampler sampler = Track(new Sampler(device, new SamplerState(MagnificationFilter: SamplerFilter.Nearest, MinificationFilter: SamplerFilter.Nearest)));

        byte[] backgroundVertices = QuadrantScene.VertexData(1.0f);
        VertexBuffer backgroundBuffer = Track(new VertexBuffer(device, (uint)backgroundVertices.Length, backgroundVertices));

        uint[] indices = [0u, 1u, 2u, 0u, 2u, 3u];
        IndexBuffer indexBuffer = Track(new IndexBuffer(device, (uint)(indices.Length * sizeof(uint)), IndexBufferFormat.UInt32, MemoryMarshal.AsBytes(indices.AsSpan())));

        VertexFormat backgroundFormat = new(
            new VertexAttribute(0, "POSITION", 0, DataFormat.R32G32Float, 0, 16),
            new VertexAttribute(1, "TEXCOORD", 0, DataFormat.R32G32Float, 8, 16));

        _backgroundVertexArray = Track(new VertexArray(device, 4, backgroundFormat, [backgroundBuffer]));
        _backgroundIndexArray = Track(new IndexArray(device, indexBuffer, 0, (uint)indices.Length));

        ShaderProgram texturedProgram = Program(device, QuadrantScene.TexturedQuadVertexShader, QuadrantScene.TexturedPixelShader);
        _backgroundSet = Track(new UniformSet(
            device,
            [new BoundUniform(0, texture, sampler)],
            texturedProgram,
            0));
        _backgroundPipeline = Pipeline(device, texturedProgram, backgroundFormat, RenderPrimitive.Triangles, NoCulling, NoDepth);

        ShaderProgram colorProgram = Program(device, ConstantColorVertexShader, ConstantColorPixelShader);
        VertexFormat colorFormat = new(new VertexAttribute(0, "POSITION", 0, DataFormat.R32G32Float, 0, 8));

        _bands = new (VertexArray, RenderPipeline)[BandCount];

        for (int index = 0; index < BlendAttachments.Length; index++)
        {
            float top = 1.0f - (index * 0.25f);
            byte[] vertices = MemoryMarshal.AsBytes(new[]
            {
                -1.0f, top,
                1.0f, top,
                1.0f, top - 0.25f,
                -1.0f, top,
                1.0f, top - 0.25f,
                -1.0f, top - 0.25f
            }.AsSpan()).ToArray();

            VertexBuffer buffer = Track(new VertexBuffer(device, (uint)vertices.Length, vertices));
            VertexArray array = Track(new VertexArray(device, 6, colorFormat, [buffer]));
            RenderPipeline pipeline = Pipeline(
                device,
                colorProgram,
                colorFormat,
                RenderPrimitive.Triangles,
                NoCulling,
                NoDepth,
                Blending(BlendAttachments[index]));

            _bands[index] = (array, pipeline);
        }
    }

    public override string Name => SceneName;

    public static BlendScene Create(RenderingDevice device) => new(device);

    public override void AssertLayout(RenderedImage image)
    {
        // Probe at x = 64, which sits in the red quadrant for the upper bands and the blue quadrant for the lower bands.
        var (opaqueRed, opaqueGreen, opaqueBlue, _) = BandPixel(image, 0);
        Assert.IsTrue(
            opaqueRed > 235 && opaqueGreen is > 145 and < 180 && opaqueBlue is > 95 and < 125,
            $"The blend-disabled band should be the plain source color, got ({opaqueRed}, {opaqueGreen}, {opaqueBlue}).");

        var (alphaRed, alphaGreen, _, _) = BandPixel(image, 1);
        Assert.IsTrue(
            alphaRed > 215 && alphaGreen < opaqueGreen - 25,
            $"The alpha band should mix the source with the red background, got ({alphaRed}, {alphaGreen}).");

        var (additiveRed, _, _, _) = BandPixel(image, 2);
        Assert.AreEqual(255, additiveRed, "The additive band over a bright background must saturate the red channel.");

        var (doubleRed, doubleGreen, _, _) = BandPixel(image, 3);
        Assert.IsTrue(
            doubleRed == 255 && doubleGreen > alphaGreen + 30,
            $"The double-additive band must be brighter than the alpha band, got ({doubleRed}, {doubleGreen}).");

        var (multiplyRed, multiplyGreen, multiplyBlue, _) = BandPixel(image, 4);
        Assert.IsTrue(
            multiplyBlue > multiplyRed && multiplyBlue > multiplyGreen && multiplyBlue < 130,
            $"The multiply band must darken toward the blue background, got ({multiplyRed}, {multiplyGreen}, {multiplyBlue}).");

        var (_, _, subtractBlue, _) = BandPixel(image, 5);
        Assert.IsTrue(subtractBlue < 10, $"The subtract band must clamp the blue channel to zero, got {subtractBlue}.");

        var (reverseRed, reverseGreen, reverseBlue, _) = BandPixel(image, 6);
        Assert.IsTrue(
            reverseRed < 20 && reverseGreen < 20 && reverseBlue > 100,
            $"The reverse-subtract band must leave only the background blue, got ({reverseRed}, {reverseGreen}, {reverseBlue}).");

        var (fadeRed, _, fadeBlue, _) = BandPixel(image, 7);
        Assert.IsTrue(
            fadeRed < 60 && fadeBlue is > 120 and < 200,
            $"The destination-only band must halve the background, got ({fadeRed}, {fadeBlue}).");
    }

    public override void Draw(RenderingDevice device, int width, int height)
    {
        long drawList = device.DrawListBeginForScreen(0, new ClearColor(0.05f, 0.06f, 0.12f, 1.0f));
        device.DrawListSetViewport(drawList, 0, 0, width, height);

        device.DrawListBindRenderPipeline(drawList, _backgroundPipeline);
        device.DrawListBindVertexArray(drawList, _backgroundVertexArray);
        device.DrawListBindIndexArray(drawList, _backgroundIndexArray);
        device.DrawListBindUniformSet(drawList, _backgroundSet, 0);
        device.DrawListDrawIndexed(drawList, _backgroundIndexArray.IndexCount);

        foreach ((VertexArray vertexArray, RenderPipeline pipeline) in _bands)
        {
            device.DrawListBindRenderPipeline(drawList, pipeline);
            device.DrawListBindVertexArray(drawList, vertexArray);
            device.DrawListDraw(drawList);
        }

        device.DrawListEnd();
    }

    /// <summary>Samples the middle of a band at x = 64.</summary>
    private static (byte Red, byte Green, byte Blue, byte Alpha) BandPixel(RenderedImage image, int band)
        => image.GetPixel(64, (32 * band) + 16);

    private static readonly ShaderSource ConstantColorVertexShader = new(

        """
        struct VertexInput
        {
            float2 position : POSITION0;
        };

        float4 main(VertexInput input) : SV_Position
        {
            return float4(input.position, 0.0, 1.0);
        }
        """);

    private static readonly ShaderSource ConstantColorPixelShader = new(

        """
        float4 main(float4 position : SV_Position) : SV_Target
        {
            return float4(0.95, 0.35, 0.15, 0.5);
        }
        """);
}


