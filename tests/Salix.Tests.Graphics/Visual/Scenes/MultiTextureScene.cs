using System.Runtime.InteropServices;

namespace Salix.Tests.Graphics;

/// <summary>
/// Multi-texture scene. One full-window quad shader samples two independent texture units and combines them, so the
/// frame only looks right when both unit assignments and both sampler bindings reach the shader. A second column mixes
/// two textures with different nearest filters to make the two slots independently visible.
/// </summary>
internal sealed class MultiTextureScene : VisualScene
{
    public const string SceneName = "multi-texture";

    private const int TextureSize = 2;

    // Sampler binding point of the second texture; in Salix each bound uniform maps to the next texture unit, so the
    // value only orders the slots and need not match the shader's own resource registers.
    private const uint SecondTextureBinding = 1;

    private readonly RenderPipeline _pipeline;
    private readonly (VertexArray VertexArray, UniformSet UniformSet)[] _cells;
    private readonly IndexArray _indexArray;

    private MultiTextureScene(RenderingDevice device)
    {
        // Two 2x2 textures with complementary colors: the left texture is red/blue, the right one green/yellow.
        Texture2D first = Track(new Texture2D(device, TextureSize, TextureSize, DataFormat.R8G8B8A8Srgb, BuildTexture((230, 40, 40), (40, 60, 220))));
        Texture2D second = Track(new Texture2D(device, TextureSize, TextureSize, DataFormat.R8G8B8A8Srgb, BuildTexture((40, 200, 60), (230, 210, 50))));

        Sampler nearest = Track(new Sampler(device, SamplerState.NearestClamp));

        uint[] indices = [0u, 1u, 2u, 0u, 2u, 3u];
        IndexBuffer indexBuffer = Track(new IndexBuffer(device, (uint)(indices.Length * sizeof(uint)), IndexBufferFormat.UInt32, MemoryMarshal.AsBytes(indices.AsSpan())));
        _indexArray = Track(new IndexArray(device, indexBuffer, 0, (uint)indices.Length));

        VertexFormat vertexFormat = new(
            new VertexAttribute(0, "POSITION", 0, DataFormat.R32G32Float, 0, 16),
            new VertexAttribute(1, "TEXCOORD", 0, DataFormat.R32G32Float, 8, 16));

        ShaderProgram program = Program(device, CombineVertexShader, CombinePixelShader);
        _pipeline = Pipeline(device, program, vertexFormat, RenderPrimitive.Triangles, NoCulling, NoDepth);

        _cells = new (VertexArray, UniformSet)[2];

        for (int index = 0; index < _cells.Length; index++)
        {
            float left = index == 0 ? -1.0f : 0.0f;
            float right = index == 0 ? 0.0f : 1.0f;
            byte[] vertices = MemoryMarshal.AsBytes(new[]
            {
                left, 1.0f, 0.0f, 0.0f,
                right, 1.0f, 1.0f, 0.0f,
                right, -1.0f, 1.0f, 1.0f,
                left, -1.0f, 0.0f, 1.0f
            }.AsSpan()).ToArray();

            VertexBuffer buffer = Track(new VertexBuffer(device, (uint)vertices.Length, vertices));
            VertexArray array = Track(new VertexArray(device, 4, vertexFormat, [buffer]));

            // The two textures are bound to consecutive units in a single uniform set.
            UniformSet set = Track(new UniformSet(
                device,
                [new BoundUniform(0, first, nearest),
                 new BoundUniform(SecondTextureBinding, second, nearest)],
                program,
                0));

            _cells[index] = (array, set);
        }
    }

    public override string Name => SceneName;

    public static MultiTextureScene Create(RenderingDevice device) => new(device);

    public override void AssertLayout(RenderedImage image)
    {
        // The shader returns (first.r, second.g, first.b * second.b). Sampling both textures at the same texel gives
        // one exact expected color per region of the 2x2 texture, so the frame pins the two unit assignments precisely.
        PixelAssert.Matches(image, 64, 64, 230, 200, 3, "top-left region (first red, second green)");
        PixelAssert.Matches(image, 64, 200, 40, 210, 42, "bottom-left region (first blue, second yellow)");
        PixelAssert.Matches(image, 192, 64, 230, 200, 3, "top-right region (first red, second green)");
        PixelAssert.Matches(image, 192, 200, 40, 210, 42, "bottom-right region (first blue, second yellow)");
    }

    public override void Draw(RenderingDevice device, int width, int height)
    {
        long drawList = device.DrawListBeginForScreen(0, new ClearColor(0.05f, 0.06f, 0.12f, 1.0f));
        device.DrawListSetViewport(drawList, 0, 0, width, height);
        device.DrawListBindRenderPipeline(drawList, _pipeline);
        device.DrawListBindIndexArray(drawList, _indexArray);

        foreach ((VertexArray vertexArray, UniformSet uniformSet) in _cells)
        {
            device.DrawListBindVertexArray(drawList, vertexArray);
            device.DrawListBindUniformSet(drawList, uniformSet, 0);
            device.DrawListDrawIndexed(drawList, _indexArray.IndexCount);
        }

        device.DrawListEnd();
    }

    /// <summary>2x2 texture whose top row is <paramref name="top"/> and bottom row is <paramref name="bottom"/>.</summary>
    private static byte[] BuildTexture((byte Red, byte Green, byte Blue) top, (byte Red, byte Green, byte Blue) bottom)
    {
        byte[] pixels = new byte[TextureSize * TextureSize * 4];

        for (int y = 0; y < TextureSize; y++)
        {
            (byte red, byte green, byte blue) = y == 0 ? top : bottom;

            for (int x = 0; x < TextureSize; x++)
            {
                int offset = ((y * TextureSize) + x) * 4;
                pixels[offset + 0] = red;
                pixels[offset + 1] = green;
                pixels[offset + 2] = blue;
                pixels[offset + 3] = 255;
            }
        }

        return pixels;
    }

    private static readonly ShaderSource CombineVertexShader = new(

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

    private static readonly ShaderSource CombinePixelShader = new(

        """
        Texture2D u_first : register(t0);
        Texture2D u_second : register(t1);
        SamplerState u_first_sampler : register(s0);
        SamplerState u_second_sampler : register(s1);

        float4 main(float4 position : SV_Position, float2 texcoord : TEXCOORD0) : SV_Target
        {
            float4 first = u_first.Sample(u_first_sampler, texcoord);
            float4 second = u_second.Sample(u_second_sampler, texcoord);
            return float4(first.r, second.g, first.b * second.b, 1.0);
        }
        """);
}
