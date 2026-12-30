using System.Runtime.InteropServices;

namespace Salix.Tests.Graphics;

/// <summary>
/// Reference scene shared by every backend: a clear color, a full-screen quad textured with a 4x4 quadrant image, and a
/// half-size quad of constant color blended at 55% alpha over it. The texture holds a white texel at its top-left, so a
/// vertically flipped image, a swapped quadrant, or a broken UV mapping is visible immediately.
/// </summary>
internal sealed class QuadrantScene : VisualScene
{
    public const string SceneName = "quadrant";

    private const int TextureSize = 4;

    private readonly Texture2D _texture;
    private readonly VertexBuffer _vertexBuffer;
    private readonly IndexBuffer _indexBuffer;
    private readonly VertexArray _vertexArray;
    private readonly IndexArray _indexArray;
    private readonly UniformSet _texturedSet;
    private readonly UniformSet _overlaySet;
    private readonly RenderPipeline _texturedPipeline;
    private readonly RenderPipeline _overlayPipeline;

    private QuadrantScene(RenderingDevice device, IndexBufferFormat indexFormat, RenderPrimitive primitive, byte[] initialTexture)
    {
        _texture = Track(new Texture2D(device, TextureSize, TextureSize, DataFormat.R8G8B8A8Srgb, initialTexture));

        Sampler sampler = Track(new Sampler(device, SamplerState.NearestClamp));

        byte[] vertexData = VertexData(1.0f);
        _vertexBuffer = Track(new VertexBuffer(device, (uint)vertexData.Length, vertexData));

        // A strip has to zig-zag over the quad; perimeter order would leave the left wedge uncovered.
        uint[] indices = primitive == RenderPrimitive.TriangleStrip ? [0u, 3u, 1u, 2u] : [0u, 1u, 2u, 0u, 2u, 3u];
        byte[] indexData = indexFormat == IndexBufferFormat.UInt16
            ? MemoryMarshal.AsBytes(indices.Select(static index => (ushort)index).ToArray().AsSpan()).ToArray()
            : MemoryMarshal.AsBytes(indices.AsSpan()).ToArray();
        _indexBuffer = Track(new IndexBuffer(device, (uint)indexData.Length, indexFormat, indexData));

        VertexFormat vertexFormat = new(PositionTexcoordAttributes);
        _vertexArray = Track(new VertexArray(device, 4, vertexFormat, [_vertexBuffer]));
        _indexArray = Track(new IndexArray(device, _indexBuffer, 0, (uint)indices.Length));

        UniformBuffer identity = Track(new UniformBuffer(device, 64, BuildTransform(1.0f)));
        UniformBuffer center = Track(new UniformBuffer(device, 64, BuildTransform(0.5f)));

        ShaderProgram texturedProgram = Program(device, TexturedVertexShader, TexturedPixelShader);
        ShaderProgram overlayProgram = Program(device, TexturedVertexShader, OverlayPixelShader);

        _texturedSet = Track(new UniformSet(
            device,
            [new BoundUniform(0, _texture, sampler),
             new BoundUniform(0, identity)],
            texturedProgram,
            0));

        _overlaySet = Track(new UniformSet(
            device,
            [new BoundUniform(0, center)],
            overlayProgram,
            0));

        _texturedPipeline = Pipeline(device, texturedProgram, vertexFormat, primitive, NoCulling, NoDepth);
        _overlayPipeline = Pipeline(device, overlayProgram, vertexFormat, primitive, NoCulling, NoDepth, Blending(new PipelineColorBlendAttachment(EnableBlend: true)));
    }

    public override string Name => SceneName;

    /// <summary>Texture the scene samples, exposed so tests can rewrite it through <see cref="Texture2D.UpdateData"/>.</summary>
    public Texture2D Texture => _texture;

    /// <summary>Vertex buffer the scene draws, exposed so tests can rewrite it through <see cref="VertexBuffer.UpdateData"/>.</summary>
    public VertexBuffer VertexBuffer => _vertexBuffer;

    public static QuadrantScene Create(RenderingDevice device) => new(device, IndexBufferFormat.UInt32, RenderPrimitive.Triangles, BuildQuadrantTexture());

    public static QuadrantScene Create(RenderingDevice device, IndexBufferFormat indexFormat, RenderPrimitive primitive)
        => new(device, indexFormat, primitive, BuildQuadrantTexture());

    /// <summary>Creates the scene over a black texture, which tests then replace through <see cref="Texture"/>.</summary>
    public static QuadrantScene CreateWithEmptyTexture(RenderingDevice device)
        => new(device, IndexBufferFormat.UInt32, RenderPrimitive.Triangles, new byte[TextureSize * TextureSize * 4]);

    public static byte[] QuadrantPixels => BuildQuadrantTexture();

    /// <summary>Interleaved position and texture coordinate of the unit quad, scaled by <paramref name="scale"/>.</summary>
    public static byte[] VertexData(float scale) => MemoryMarshal.AsBytes(new[]
    {
        -scale, scale, 0.0f, 0.0f,
        scale, scale, 1.0f, 0.0f,
        scale, -scale, 1.0f, 1.0f,
        -scale, -scale, 0.0f, 1.0f
    }.AsSpan()).ToArray();

    public override void AssertLayout(RenderedImage image)
    {
        PixelAssert.Matches(image, 32, 32, 255, 255, 255, "top-left marker texel of the quadrant scene");
        PixelAssert.Matches(image, 200, 32, 40, 200, 60, "top-right quadrant of the quadrant scene");
        PixelAssert.Matches(image, 32, 200, 50, 80, 220, "bottom-left quadrant of the quadrant scene");
        PixelAssert.Matches(image, 200, 200, 230, 200, 60, "bottom-right quadrant of the quadrant scene");
    }

    public override void Draw(RenderingDevice device, int width, int height)
    {
        long drawList = device.DrawListBeginForScreen(0, new ClearColor(0.05f, 0.06f, 0.12f, 1.0f));
        device.DrawListSetViewport(drawList, 0, 0, width, height);
        device.DrawListBindVertexArray(drawList, _vertexArray);
        device.DrawListBindIndexArray(drawList, _indexArray);

        device.DrawListBindRenderPipeline(drawList, _texturedPipeline);
        device.DrawListBindUniformSet(drawList, _texturedSet, 0);
        device.DrawListDrawIndexed(drawList, _indexArray.IndexCount);

        device.DrawListBindRenderPipeline(drawList, _overlayPipeline);
        device.DrawListBindUniformSet(drawList, _overlaySet, 0);
        device.DrawListDrawIndexed(drawList, _indexArray.IndexCount);

        device.DrawListEnd();
    }

    /// <summary>Column-major mat4 that scales the unit quad, uploaded straight into the std140/cbuffer block.</summary>
    private static ReadOnlySpan<byte> BuildTransform(float scale)
    {
        float[] matrix =
        [
            scale, 0.0f, 0.0f, 0.0f,
            0.0f, scale, 0.0f, 0.0f,
            0.0f, 0.0f, 1.0f, 0.0f,
            0.0f, 0.0f, 0.0f, 1.0f
        ];

        return MemoryMarshal.AsBytes(matrix.AsSpan());
    }

    /// <summary>4x4 RGBA texture, top row first: four colored quadrants with a white marker texel in the top-left.</summary>
    private static byte[] BuildQuadrantTexture()
    {
        (byte Red, byte Green, byte Blue)[] quadrants = [(220, 40, 40), (40, 200, 60), (50, 80, 220), (230, 200, 60)];
        byte[] pixels = new byte[TextureSize * TextureSize * 4];

        for (int y = 0; y < TextureSize; y++)
        {
            for (int x = 0; x < TextureSize; x++)
            {
                (byte red, byte green, byte blue) = (x, y) == (0, 0) ? ((byte)255, (byte)255, (byte)255) : quadrants[((y / 2) * 2) + (x / 2)];
                int offset = ((y * TextureSize) + x) * 4;

                pixels[offset + 0] = red;
                pixels[offset + 1] = green;
                pixels[offset + 2] = blue;
                pixels[offset + 3] = 255;
            }
        }

        return pixels;
    }

    private static readonly VertexAttribute[] PositionTexcoordAttributes =
    [
        new VertexAttribute(0, "POSITION", 0, DataFormat.R32G32Float, 0, 16),
        new VertexAttribute(1, "TEXCOORD", 0, DataFormat.R32G32Float, 8, 16)
    ];

    internal static readonly ShaderSource TexturedVertexShader = new(

        """
        cbuffer Transform : register(b0)
        {
            float4x4 u_transform;
        };

        struct VertexInput
        {
            float2 position : POSITION0;
            float2 texcoord : TEXCOORD0;
        };

        struct VertexOutput
        {
            float4 position : SV_Position;
            float2 texcoord : TEXCOORD0;
        };

        VertexOutput main(VertexInput input)
        {
            VertexOutput output;
            output.position = mul(u_transform, float4(input.position, 0.0, 1.0));
            output.texcoord = input.texcoord;
            return output;
        }
        """);

    /// <summary>Textured quad shader for scenes whose vertices are already in clip space, so it declares no uniform block.</summary>
    internal static readonly ShaderSource TexturedQuadVertexShader = new(

        """
        struct VertexInput
        {
            float2 position : POSITION0;
            float2 texcoord : TEXCOORD0;
        };

        struct VertexOutput
        {
            float4 position : SV_Position;
            float2 texcoord : TEXCOORD0;
        };

        VertexOutput main(VertexInput input)
        {
            VertexOutput output;
            output.position = float4(input.position, 0.0, 1.0);
            output.texcoord = input.texcoord;
            return output;
        }
        """);

    internal static readonly ShaderSource TexturedPixelShader = new(

        """
        Texture2D u_texture : register(t0);
        SamplerState u_sampler : register(s0);

        float4 main(float4 position : SV_Position, float2 texcoord : TEXCOORD0) : SV_Target
        {
            return u_texture.Sample(u_sampler, texcoord);
        }
        """);

    private static readonly ShaderSource OverlayPixelShader = new(

        """
        float4 main(float4 position : SV_Position) : SV_Target
        {
            return float4(0.95, 0.55, 0.15, 0.55);
        }
        """);
}


