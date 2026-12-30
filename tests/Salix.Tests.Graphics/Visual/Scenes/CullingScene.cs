using System.Runtime.InteropServices;

namespace Salix.Tests.Graphics;

/// <summary>
/// Culling scene used by the convention-independent winding test. It holds two triangles of identical shape placed side
/// by side with opposite winding, and can draw them with culling disabled, back-face culling, or front-face culling.
/// Which triangle survives depends on the API's winding convention, but exactly one must survive either way.
/// </summary>
internal sealed class CullingScene : VisualScene
{
    private readonly VertexArray _vertexArray;
    private readonly RenderPipeline _disabledPipeline;
    private readonly RenderPipeline _backPipeline;
    private readonly RenderPipeline _frontPipeline;
    private readonly RenderPipeline _frontClockwisePipeline;
    private readonly RenderPipeline _backClockwisePipeline;

    private CullingScene(RenderingDevice device)
    {
        byte[] vertices = MemoryMarshal.AsBytes(new[]
        {
            -0.9f, -0.4f,
            -0.4f, -0.4f,
            -0.65f, 0.4f,
            0.4f, -0.4f,
            0.65f, 0.4f,
            0.9f, -0.4f
        }.AsSpan()).ToArray();

        VertexBuffer buffer = Track(new VertexBuffer(device, (uint)vertices.Length, vertices));
        VertexFormat vertexFormat = new(new VertexAttribute(0, "POSITION", 0, DataFormat.R32G32Float, 0, 8));
        _vertexArray = Track(new VertexArray(device, 6, vertexFormat, [buffer]));

        ShaderProgram program = Program(
            device,
            new ShaderSource("""
                struct VertexInput
                {
                    float2 position : POSITION0;
                };

                float4 main(VertexInput input) : SV_Position
                {
                    return float4(input.position, 0.0, 1.0);
                }
                """),
            new ShaderSource("""
                float4 main(float4 position : SV_Position) : SV_Target
                {
                    return float4(0.95, 0.85, 0.2, 1.0);
                }
                """));

        _disabledPipeline = Pipeline(device, program, vertexFormat, RenderPrimitive.Triangles, NoCulling, NoDepth);
        _backPipeline = Pipeline(
            device,
            program,
            vertexFormat,
            RenderPrimitive.Triangles,
            new PipelineRasterizationState(CullMode: PolygonCullMode.Back),
            NoDepth);
        _frontPipeline = Pipeline(
            device,
            program,
            vertexFormat,
            RenderPrimitive.Triangles,
            new PipelineRasterizationState(CullMode: PolygonCullMode.Front),
            NoDepth);

        // The same culling modes with the opposite front-face winding, so the winding convention can be compared too.
        _backClockwisePipeline = Pipeline(
            device,
            program,
            vertexFormat,
            RenderPrimitive.Triangles,
            new PipelineRasterizationState(CullMode: PolygonCullMode.Back, FrontFace: PolygonFrontFace.Clockwise),
            NoDepth);
        _frontClockwisePipeline = Pipeline(
            device,
            program,
            vertexFormat,
            RenderPrimitive.Triangles,
            new PipelineRasterizationState(CullMode: PolygonCullMode.Front, FrontFace: PolygonFrontFace.Clockwise),
            NoDepth);
    }

    public override string Name => "culling";

    public static CullingScene Create(RenderingDevice device) => new(device);

    public override void Draw(RenderingDevice device, int width, int height) => Draw(device, width, height, PolygonCullMode.Disabled);

    public void Draw(RenderingDevice device, int width, int height, PolygonCullMode cullMode)
    {
        Draw(device, width, height, cullMode, PolygonFrontFace.CounterClockwise);
    }

    public void Draw(RenderingDevice device, int width, int height, PolygonCullMode cullMode, PolygonFrontFace frontFace)
    {
        long drawList = device.DrawListBeginForScreen(0, new ClearColor(0.05f, 0.06f, 0.12f, 1.0f));
        device.DrawListSetViewport(drawList, 0, 0, width, height);
        device.DrawListBindRenderPipeline(drawList, ResolvePipeline(cullMode, frontFace));
        device.DrawListBindVertexArray(drawList, _vertexArray);
        device.DrawListDraw(drawList);
        device.DrawListEnd();
    }

    private RenderPipeline ResolvePipeline(PolygonCullMode cullMode, PolygonFrontFace frontFace)
    {
        if (frontFace == PolygonFrontFace.Clockwise)
        {
            return cullMode == PolygonCullMode.Front ? _frontClockwisePipeline : _backClockwisePipeline;
        }

        return cullMode switch
        {
            PolygonCullMode.Back => _backPipeline,
            PolygonCullMode.Front => _frontPipeline,
            _ => _disabledPipeline
        };
    }
}
