using System.Numerics;
using System.Runtime.InteropServices;

namespace Salix.Tests.Graphics;

/// <summary>
/// Wireframe scene. Two separate triangles are drawn as a solid white fill and then, with wireframe enabled, as their
/// outline: the left triangle is filled and the right triangle is only outlined. Both cover an honestly computable pixel
/// set, so the probes check one filled interior point and prove that each wireframe sample is either the edge color or
/// the clear color, with most interior points staying clear. Solid Direct3D and OpenGL agree on these triangles; the
/// wireframe rasterization rules differ, so the probes never require a pixel to sit exactly on a line.
/// </summary>
internal sealed class WireframeScene : VisualScene
{
    public const string SceneName = "wireframe";

    private const int ClearRed = 63;
    private const int ClearGreen = 69;
    private const int ClearBlue = 97;

    // Solid triangle: x -0.95..-0.55, y -0.55..0.55 (pixels roughly x 6..57, y 70..198).
    private static readonly Vector2[] SolidTriangle =
    [
        new(-0.95f, -0.55f),
        new(-0.55f, -0.55f),
        new(-0.75f, 0.55f)
    ];

    // Wireframe triangle: x 0.15..0.55, y -0.55..0.55 (pixels roughly x 147..198, y 70..198).
    private static readonly Vector2[] WireTriangle =
    [
        new(0.15f, -0.55f),
        new(0.55f, -0.55f),
        new(0.35f, 0.55f)
    ];

    private readonly RenderPipeline _fillPipeline;
    private readonly RenderPipeline _wirePipeline;
    private readonly VertexArray _filledArray;
    private readonly VertexArray _wireArray;

    private WireframeScene(RenderingDevice device)
    {
        VertexFormat vertexFormat = new(new VertexAttribute(0, "POSITION", 0, DataFormat.R32G32Float, 0, 8));
        ShaderProgram program = Program(device, PositionVertexShader, SolidPixelShader);

        VertexBuffer filledBuffer = Track(new VertexBuffer(device, (uint)(SolidTriangle.Length * 8), Flatten(SolidTriangle)));
        VertexBuffer wireBuffer = Track(new VertexBuffer(device, (uint)(WireTriangle.Length * 8), Flatten(WireTriangle)));

        _filledArray = Track(new VertexArray(device, 3, vertexFormat, [filledBuffer]));
        _wireArray = Track(new VertexArray(device, 3, vertexFormat, [wireBuffer]));

        _fillPipeline = Pipeline(device, program, vertexFormat, RenderPrimitive.Triangles, NoCulling, NoDepth);
        _wirePipeline = Pipeline(
            device,
            program,
            vertexFormat,
            RenderPrimitive.Triangles,
            new PipelineRasterizationState(Wireframe: true, CullMode: PolygonCullMode.Disabled),
            NoDepth);
    }

    public override string Name => SceneName;

    public static WireframeScene Create(RenderingDevice device) => new(device);

    public override void AssertLayout(RenderedImage image)
    {
        // The solid triangle's centroid sits well inside the fill, away from any edge.
        (int solidX, int solidY) = Pixel(Centroid(SolidTriangle));
        PixelAssert.Matches(image, solidX, solidY, 246, 246, 246, "interior of the solid triangle");

        // The wireframe triangle paints its outline over a clear interior. Every pixel inside its silhouette must be
        // either the wire color or the clear color, and enough interior pixels stay clear.
        int clearInterior = 0;
        int silhouettePixels = 0;

        for (int y = 70; y <= 198; y++)
        {
            for (int x = 147; x <= 198; x++)
            {
                if (!InsideTriangle(WireTriangle, x, y))
                {
                    continue;
                }

                silhouettePixels++;

                var (red, green, blue, _) = image.GetPixel(x, y);
                bool isWire = Math.Abs(red - 235) <= 20 && Math.Abs(green - 235) <= 20 && Math.Abs(blue - 235) <= 20;
                bool isClear = IsClear(image, x, y, ClearRed, ClearGreen, ClearBlue);

                Assert.IsTrue(isWire || isClear, $"Wireframe pixel ({x}, {y}) is ({red}, {green}, {blue}); expected wire or clear.");

                if (isClear)
                {
                    clearInterior++;
                }
            }
        }

        Assert.IsGreaterThan(0, silhouettePixels, "The wireframe triangle must cover some pixels.");
        Assert.IsGreaterThan(0, clearInterior, "The wireframe triangle interior must stay at the clear color between its edges.");
    }

    public override void Draw(RenderingDevice device, int width, int height)
    {
        long drawList = device.DrawListBeginForScreen(0, new ClearColor(0.05f, 0.06f, 0.12f, 1.0f));
        device.DrawListSetViewport(drawList, 0, 0, width, height);

        device.DrawListBindRenderPipeline(drawList, _fillPipeline);
        device.DrawListBindVertexArray(drawList, _filledArray);
        device.DrawListDraw(drawList);

        device.DrawListBindRenderPipeline(drawList, _wirePipeline);
        device.DrawListBindVertexArray(drawList, _wireArray);
        device.DrawListDraw(drawList);

        device.DrawListEnd();
    }

    private static Vector2 Centroid(Vector2[] triangle) => (triangle[0] + triangle[1] + triangle[2]) / 3.0f;

    /// <summary>Point-in-triangle test in the pixel space the probes operate in.</summary>
    private static bool InsideTriangle(Vector2[] triangle, int x, int y)
    {
        (int px0, int py0) = Pixel(triangle[0]);
        (int px1, int py1) = Pixel(triangle[1]);
        (int px2, int py2) = Pixel(triangle[2]);
        Vector2 p0 = new(px0, py0);
        Vector2 p1 = new(px1, py1);
        Vector2 p2 = new(px2, py2);
        Vector2 point = new(x, y);

        float d1 = Sign(point, p0, p1);
        float d2 = Sign(point, p1, p2);
        float d3 = Sign(point, p2, p0);

        bool hasNegative = d1 < 0 || d2 < 0 || d3 < 0;
        bool hasPositive = d1 > 0 || d2 > 0 || d3 > 0;

        return !(hasNegative && hasPositive);
    }

    private static float Sign(Vector2 p1, Vector2 p2, Vector2 p3)
        => ((p1.X - p3.X) * (p2.Y - p3.Y)) - ((p2.X - p3.X) * (p1.Y - p3.Y));

    private static (int X, int Y) Pixel(Vector2 clip) => ((int)MathF.Round((clip.X + 1.0f) * 128.0f), (int)MathF.Round((1.0f - clip.Y) * 128.0f));

    private static byte[] Flatten(Vector2[] vertices)
    {
        float[] data = new float[vertices.Length * 2];

        for (int index = 0; index < vertices.Length; index++)
        {
            data[index * 2] = vertices[index].X;
            data[(index * 2) + 1] = vertices[index].Y;
        }

        return MemoryMarshal.AsBytes(data.AsSpan()).ToArray();
    }

    private static readonly ShaderSource PositionVertexShader = new(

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

    private static readonly ShaderSource SolidPixelShader = new(

        """
        float4 main(float4 position : SV_Position) : SV_Target
        {
            return float4(0.92, 0.92, 0.92, 1.0);
        }
        """);
}
