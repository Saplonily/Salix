using System.Runtime.InteropServices;
using System.Text;

namespace Salix.Tests.Graphics;

internal sealed class OffscreenDraw : IDisposable
{
    public static readonly ClearColor Black = new(0, 0, 0, 1);

    private readonly RenderingDevice _device;
    private readonly Stack<IDisposable> _resources = [];
    private readonly ShaderProgram _program;
    private readonly VertexFormat _vertexFormat;

    public OffscreenDraw(RenderingDevice device, ShaderSource? fragmentSource = null)
    {
        _device = device;
        _vertexFormat = new(new VertexAttribute(0, "POSITION", 0, DataFormat.R32G32B32Float, 0, 12));
        ShaderSource fragment = fragmentSource ?? FragmentWhite;
        using Shader vertex = new(device, ShaderStage.Vertex, SpirvCompiler.Compile(VertexSource.Hlsl, ShaderStage.Vertex));
        using Shader pixel = new(device, ShaderStage.Fragment, SpirvCompiler.Compile(fragment.Hlsl, ShaderStage.Fragment));
        _program = Own(new ShaderProgram(device, vertex, pixel));
    }

    internal ShaderProgram Program => _program;

    internal VertexFormat VertexFormat => _vertexFormat;

    public static Texture2D Attachment(RenderingDevice device, int width, int height, DataFormat format = DataFormat.R8G8B8A8Unorm,
        TextureSamples samples = TextureSamples.Samples1)
        => new(device, format is DataFormat.Depth24Stencil8 or DataFormat.Depth32Float
            ? TextureFormat.DepthStencil(width, height, format, samples)
            : TextureFormat.ColorAttachment(width, height, format, samples));

    public static long Begin(RenderingDevice device, Framebuffer framebuffer, ReadOnlySpan<ClearColor> colors,
        InitialAction initialDepth = InitialAction.Discard, uint clearStencil = 0)
        => device.DrawListBegin(framebuffer, InitialAction.Clear, FinalAction.Read, initialDepth,
            FinalAction.Read, colors, clearStencil: clearStencil);

    public RenderPipeline Pipeline(Framebuffer framebuffer, PipelineDepthStencilState? depthStencil = null,
        TextureSamples samples = TextureSamples.Samples1, int colorCount = 1,
        PolygonFrontFace frontFace = PolygonFrontFace.CounterClockwise)
        => Own(new RenderPipeline(_device, _program, framebuffer.Format, _vertexFormat,
            RenderPrimitive.Triangles, new PipelineRasterizationState(CullMode: PolygonCullMode.Disabled, FrontFace: frontFace),
            new PipelineMultisampleState(samples), depthStencil ?? new PipelineDepthStencilState(EnableDepthTest: false, EnableDepthWrite: false),
            new PipelineColorBlendState { Attachments = new PipelineColorBlendAttachment[colorCount] }));

    public VertexArray Rectangle(float left, float right, float bottom, float top, float z = 0.5f, bool reverse = false)
        => reverse
            ? Vertices([left, top, z, right, bottom, z, right, top, z, left, top, z, left, bottom, z, right, bottom, z])
            : Vertices([left, top, z, right, top, z, right, bottom, z, left, top, z, right, bottom, z, left, bottom, z]);

    public VertexArray Vertices(ReadOnlySpan<float> vertices)
    {
        ReadOnlySpan<byte> bytes = MemoryMarshal.AsBytes(vertices);
        VertexBuffer buffer = Own(new VertexBuffer(_device, (uint)bytes.Length, bytes));
        return Own(new VertexArray(_device, (uint)(vertices.Length / 3), _vertexFormat, [buffer]));
    }

    public void Draw(long list, RenderPipeline pipeline, VertexArray vertices, int width, int height)
    {
        _device.DrawListSetViewport(list, 0, 0, width, height);
        _device.DrawListBindRenderPipeline(list, pipeline);
        _device.DrawListBindVertexArray(list, vertices);
        _device.DrawListDraw(list);
    }

    public static void Pixel(byte[] pixels, int width, int x, int y, (int R, int G, int B, int A) expected, int tolerance = 0,
        string? context = null)
    {
        int i = ((y * width) + x) * 4;
        var actual = ((int)pixels[i], (int)pixels[i + 1], (int)pixels[i + 2], (int)pixels[i + 3]);
        Assert.IsTrue(Math.Abs(expected.R - actual.Item1) <= tolerance && Math.Abs(expected.G - actual.Item2) <= tolerance &&
            Math.Abs(expected.B - actual.Item3) <= tolerance && Math.Abs(expected.A - actual.Item4) <= tolerance,
            $"Pixel ({x}, {y}) was {actual}; expected RGBA {expected} (±{tolerance}). {context}");
    }

    public void Dispose()
    {
        while (_resources.TryPop(out IDisposable? resource))
        {
            resource.Dispose();
        }
    }

    private T Own<T>(T resource) where T : IDisposable
    {
        _resources.Push(resource);
        return resource;
    }

    private static readonly ShaderSource VertexSource = new(

        "float4 main(float3 position : POSITION0) : SV_Position { return float4(position, 1); }");

    private static readonly ShaderSource FragmentWhite = new(

        "float4 main() : SV_Target { return float4(1, 1, 1, 1); }");
}

