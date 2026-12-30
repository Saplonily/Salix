using System.Runtime.InteropServices;

namespace Salix.Tests.Graphics;

/// <summary>
/// Instancing scene. One unit quad is drawn four times from per-instance offset, rotation, scale, and color attributes,
/// so the frame shows four rotated quads of different sizes and colors. It covers per-instance vertex stepping with
/// multiple attributes in the instance buffer, and the <c>instances</c> argument of <c>DrawListDrawIndexed</c>.
/// </summary>
internal sealed class InstancingScene : VisualScene
{
    public const string SceneName = "instancing";

    private readonly RenderPipeline _pipeline;
    private readonly UniformSet _uniformSet;
    private readonly VertexArray _vertexArray;
    private readonly IndexArray _indexArray;

    private InstancingScene(RenderingDevice device)
    {
        byte[] quad = MemoryMarshal.AsBytes(new[]
        {
            -1.0f, 1.0f,
            1.0f, 1.0f,
            1.0f, -1.0f,
            -1.0f, -1.0f
        }.AsSpan()).ToArray();

        VertexBuffer quadBuffer = Track(new VertexBuffer(device, (uint)quad.Length, quad));

        // Per instance: offset (2 floats), rotation in radians and uniform scale (2 floats), color (4 floats).
        byte[] instances = MemoryMarshal.AsBytes(new[]
        {
            -0.5f, 0.5f, MathF.PI / 4.0f, 0.9f, 0.85f, 0.25f, 0.2f, 1.0f,
            0.5f, 0.5f, -0.35f, 0.7f, 0.2f, 0.8f, 0.3f, 1.0f,
            -0.5f, -0.5f, 1.2f, 0.55f, 0.25f, 0.4f, 0.9f, 1.0f,
            0.5f, -0.5f, -2.0f, 0.45f, 0.95f, 0.85f, 0.2f, 1.0f
        }.AsSpan()).ToArray();

        VertexBuffer instanceBuffer = Track(new VertexBuffer(device, (uint)instances.Length, instances));

        uint[] indices = [0u, 1u, 2u, 0u, 2u, 3u];
        IndexBuffer indexBuffer = Track(new IndexBuffer(device, (uint)(indices.Length * sizeof(uint)), IndexBufferFormat.UInt32, MemoryMarshal.AsBytes(indices.AsSpan())));

        VertexFormat vertexFormat = new(
            new VertexAttribute(0, "POSITION", 0, DataFormat.R32G32Float, 0, 8),
            new VertexAttribute(1, "INSTANCE_OFFSET", 0, DataFormat.R32G32Float, 0, 32, VertexFrequency.Instance),
            new VertexAttribute(2, "INSTANCE_ROTATION_SCALE", 0, DataFormat.R32G32Float, 8, 32, VertexFrequency.Instance),
            new VertexAttribute(3, "INSTANCE_COLOR", 0, DataFormat.R32G32B32A32Float, 16, 32, VertexFrequency.Instance));

        _vertexArray = Track(new VertexArray(device, 4, vertexFormat, [quadBuffer, instanceBuffer]));
        _indexArray = Track(new IndexArray(device, indexBuffer, 0, (uint)indices.Length));

        ShaderProgram program = Program(
            device,
            new ShaderSource("""
                struct VertexInput
                {
                    float2 position : POSITION0;
                    float2 offset : INSTANCE_OFFSET0;
                    float2 rotationScale : INSTANCE_ROTATION_SCALE0;
                    float4 color : INSTANCE_COLOR0;
                };

                struct VertexOutput
                {
                    float4 position : SV_Position;
                    float4 color : INSTANCE_COLOR0;
                };

                VertexOutput main(VertexInput input)
                {
                    VertexOutput output;
                    float sine, cosine;
                    sincos(input.rotationScale.x, sine, cosine);
                    float2x2 rotation = float2x2(cosine, -sine, sine, cosine);

                    output.position = float4(mul(rotation, input.position * 0.3 * input.rotationScale.y) + input.offset, 0.0, 1.0);
                    output.color = input.color;
                    return output;
                }
                """),
            new ShaderSource("""
                float4 main(float4 position : SV_Position, float4 color : INSTANCE_COLOR0) : SV_Target
                {
                    return color;
                }
                """));

        _uniformSet = Track(new UniformSet(device, [], program, 0));
        _pipeline = Pipeline(device, program, vertexFormat, RenderPrimitive.Triangles, NoCulling, NoDepth);
    }

    public override string Name => SceneName;

    public static InstancingScene Create(RenderingDevice device) => new(device);

    public override void AssertLayout(RenderedImage image)
    {
        PixelAssert.ChannelDominant(image, 64, 64, 'R', "top-left instance");
        PixelAssert.ChannelDominant(image, 192, 64, 'G', "top-right instance");
        PixelAssert.ChannelDominant(image, 64, 192, 'B', "bottom-left instance");

        var (yellowRed, yellowGreen, yellowBlue, _) = image.GetPixel(192, 192);
        Assert.IsTrue(
            yellowRed > 230 && yellowGreen > 210 && yellowBlue < 160,
            $"The bottom-right instance should be yellow, got ({yellowRed}, {yellowGreen}, {yellowBlue}).");

        // The top-left instance is rotated by 45 degrees and scaled to 0.9, so its silhouette reaches further along x
        // than the unrotated half extent: this pixel is covered only because the per-instance transform is applied.
        int rotatedProbeX = 64 + (int)MathF.Round(0.33f * 128.0f);
        PixelAssert.ChannelDominant(image, rotatedProbeX, 64, 'R', "rotated top-left instance");
    }

    public override void Draw(RenderingDevice device, int width, int height)
    {
        long drawList = device.DrawListBeginForScreen(0, new ClearColor(0.05f, 0.06f, 0.12f, 1.0f));
        device.DrawListSetViewport(drawList, 0, 0, width, height);
        device.DrawListBindRenderPipeline(drawList, _pipeline);
        device.DrawListBindVertexArray(drawList, _vertexArray);
        device.DrawListBindIndexArray(drawList, _indexArray);
        device.DrawListBindUniformSet(drawList, _uniformSet, 0);
        device.DrawListDrawIndexed(drawList, _indexArray.IndexCount, instances: 4);
        device.DrawListEnd();
    }
}

