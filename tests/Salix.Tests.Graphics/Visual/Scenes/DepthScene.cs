using System.Globalization;
using System.Runtime.InteropServices;

namespace Salix.Tests.Graphics;

/// <summary>
/// Depth scene. Every row draws the same pair of overlapping quads (near green at z = 0.25, far red at z = 0.75), always
/// far first, and differs only in the depth compare operator, so the overlap area reports whether the later near quad
/// passed. The depth buffer is cleared to 1.0, so the rows read as follows:
/// <list type="bullet">
/// <item><see cref="CompareOperator.Never"/>: nothing passes, the whole row stays empty;</item>
/// <item><see cref="CompareOperator.Less"/>: the near quad is nearer, it passes and wins, the overlap turns green;</item>
/// <item><see cref="CompareOperator.Equal"/>: the near depth differs from the written far depth, the near quad fails;</item>
/// <item><see cref="CompareOperator.LessOrEqual"/>: the near quad passes, the overlap turns green;</item>
/// <item><see cref="CompareOperator.Greater"/>: the near quad is not greater, it fails;</item>
/// <item><see cref="CompareOperator.NotEqual"/>: the depths differ, the near quad passes, the overlap turns green;</item>
/// <item><see cref="CompareOperator.GreaterOrEqual"/>: the near quad is not greater and not equal, it fails;</item>
/// <item><see cref="CompareOperator.Always"/>: the near quad passes, the overlap turns green.</item>
/// </list>
/// A near-then-far row with <see cref="CompareOperator.Less"/> closes the matrix by checking that an already written,
/// nearer depth rejects the later far quad.
/// </summary>
internal sealed class DepthScene : VisualScene
{
    public const string SceneName = "depth";

    private const int RowCount = 9;

    private static readonly (bool NearFirst, CompareOperator Compare)[] Rows =
    [
        (false, CompareOperator.Never),
        (false, CompareOperator.Less),
        (false, CompareOperator.Equal),
        (false, CompareOperator.LessOrEqual),
        (false, CompareOperator.Greater),
        (false, CompareOperator.NotEqual),
        (false, CompareOperator.GreaterOrEqual),
        (false, CompareOperator.Always),
        (true, CompareOperator.Less)
    ];

    /// <summary>Expected color of the overlap area per row: near green ('G'), far red ('R'), or empty ('E').</summary>
    private static readonly char[] ExpectedOverlap = ['E', 'G', 'E', 'G', 'E', 'G', 'E', 'G', 'G'];

    private readonly (VertexArray VertexArray, RenderPipeline Pipeline)[] _draws;

    private DepthScene(RenderingDevice device)
    {
        VertexFormat vertexFormat = new(new VertexAttribute(0, "POSITION", 0, DataFormat.R32G32B32Float, 0, 12));
        ShaderProgram nearProgram = Program(device, PositionVertexShader, ConstantPixelShader(0.2f, 0.85f, 0.3f));
        ShaderProgram farProgram = Program(device, PositionVertexShader, ConstantPixelShader(0.9f, 0.25f, 0.2f));

        CompareOperator[] operators = Enum.GetValues<CompareOperator>();
        RenderPipeline[,] pipelines = new RenderPipeline[2, operators.Length];

        for (int state = 0; state < operators.Length; state++)
        {
            PipelineDepthStencilState depthStencil = new(
                EnableDepthTest: true,
                EnableDepthWrite: true,
                DepthCompareOperator: operators[state]);

            pipelines[0, state] = Pipeline(device, nearProgram, vertexFormat, RenderPrimitive.Triangles, NoCulling, depthStencil);
            pipelines[1, state] = Pipeline(device, farProgram, vertexFormat, RenderPrimitive.Triangles, NoCulling, depthStencil);
        }

        _draws = new (VertexArray, RenderPipeline)[RowCount * 2];

        for (int row = 0; row < RowCount; row++)
        {
            float top = 1.0f - (row * (2.0f / RowCount));
            float bottom = top - (2.0f / RowCount);

            VertexArray nearArray = CreateQuad(device, vertexFormat, -0.9f, 0.05f, bottom, top, 0.25f);
            VertexArray farArray = CreateQuad(device, vertexFormat, -0.45f, 0.45f, bottom, top, 0.75f);
            int state = (int)Rows[row].Compare;

            _draws[(row * 2) + 0] = Rows[row].NearFirst
                ? (nearArray, pipelines[0, state])
                : (farArray, pipelines[1, state]);
            _draws[(row * 2) + 1] = Rows[row].NearFirst
                ? (farArray, pipelines[1, state])
                : (nearArray, pipelines[0, state]);
        }
    }

    public override string Name => SceneName;

    public static DepthScene Create(RenderingDevice device) => new(device);

    public override void AssertLayout(RenderedImage image)
    {
        for (int row = 0; row < RowCount; row++)
        {
            int y = RowCenterPixel(row);
            char expected = ExpectedOverlap[row];

            if (expected == 'E')
            {
                // Nothing passes the depth test, so the whole row keeps the clear color.
                PixelAssert.SameAs(image, 38, y, 0, 0, $"empty depth row {row}");
                PixelAssert.SameAs(image, 110, y, 0, 0, $"empty depth row {row}");
                PixelAssert.SameAs(image, 166, y, 0, 0, $"empty depth row {row}");
                continue;
            }

            PixelAssert.ChannelDominant(image, 38, y, 'G', $"near-only area of depth row {row}");
            PixelAssert.ChannelDominant(image, 166, y, 'R', $"far-only area of depth row {row}");
            PixelAssert.ChannelDominant(image, 110, y, expected, $"overlap area of depth row {row}");
        }
    }

    public override void Draw(RenderingDevice device, int width, int height)
    {
        long drawList = device.DrawListBeginForScreen(0, new ClearColor(0.05f, 0.06f, 0.12f, 1.0f));
        device.DrawListSetViewport(drawList, 0, 0, width, height);

        foreach ((VertexArray vertexArray, RenderPipeline pipeline) in _draws)
        {
            device.DrawListBindRenderPipeline(drawList, pipeline);
            device.DrawListBindVertexArray(drawList, vertexArray);
            device.DrawListDraw(drawList);
        }

        device.DrawListEnd();
    }

    private static int RowCenterPixel(int row) => (int)MathF.Round((((row + 0.5f) * (2.0f / RowCount)) / 2.0f) * 256.0f);

    private VertexArray CreateQuad(RenderingDevice device, VertexFormat vertexFormat, float left, float right, float bottom, float top, float depth)
    {
        byte[] vertices = MemoryMarshal.AsBytes(new[]
        {
            left, top, depth,
            right, top, depth,
            right, bottom, depth,
            left, top, depth,
            right, bottom, depth,
            left, bottom, depth
        }.AsSpan()).ToArray();

        VertexBuffer buffer = Track(new VertexBuffer(device, (uint)vertices.Length, vertices));
        return Track(new VertexArray(device, 6, vertexFormat, [buffer]));
    }

    private static ShaderSource ConstantPixelShader(float red, float green, float blue) => new(
        $$"""
        float4 main(float4 position : SV_Position) : SV_Target
        {
            return float4({{Format(red)}}f, {{Format(green)}}f, {{Format(blue)}}f, 1.0);
        }
        """);

    private static string Format(float value) => value.ToString("0.0###", CultureInfo.InvariantCulture);

    private static readonly ShaderSource PositionVertexShader = new(

        """
        struct VertexInput
        {
            float3 position : POSITION0;
        };

        float4 main(VertexInput input) : SV_Position
        {
            return float4(input.position, 1.0);
        }
        """);
}

