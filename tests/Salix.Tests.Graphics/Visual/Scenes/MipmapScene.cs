using System.Runtime.InteropServices;

namespace Salix.Tests.Graphics;

/// <summary>
/// Mipmap scene. One 2D texture carries three mip levels: level 0 mixes four quadrants and each coarser level collapses
/// to a single averaged color, so the chain reads 4x4 multi-color, 2x2 grayer, 1x1 blue. Sampler trilinear filtering is
/// what selects a higher level, and a plain minified quad would sit at level 1 rather than level 2. So the right cell
/// turns off interpolation of the texture coordinate (<c>flat</c>/<c>nointerpolation</c>) and reads the per-vertex LOD
/// selector instead: each of its two triangles pins one corner's coordinate, the derivative is undefined, and the shader
/// adds a large explicit LOD bias so the coarsest 1x1 level is selected, showing its blue. A backend that ignores the
/// mip chain or the per-level uploads shows level 0 (four quadrants) in the right cell instead of one flat color.
/// </summary>
internal sealed class MipmapScene : VisualScene
{
    public const string SceneName = "mipmap";

    private const int TextureSize = 4;
    private const int MipLevels = 3;

    // Explicit LOD per cell: the left cell forces level 0 (base), the right cell forces level 2 (1x1 corner).
    private const float BaseLod = 0.0f;
    private const float CoarseLod = 2.0f;

    private readonly (VertexArray VertexArray, UniformSet UniformSet)[] _cells;
    private readonly (RenderPipeline Pipeline, float Lod)[] _pipelines;
    private readonly IndexArray _indexArray;

    private MipmapScene(RenderingDevice device)
    {
        // Level 0 fills the initial subresource set, which a default-usage Direct3D texture requires; the coarser levels
        // are uploaded through UpdateData so the per-level upload path is what the frame depends on.
        TextureFormat format = new(DataFormat.R8G8B8A8Srgb, TextureSize, TextureSize, Mipmaps: MipLevels);
        Texture2D texture = Track(new Texture2D(device, format, BuildLevel(0)));
        texture.UpdateData(BuildLevel(1), mipmap: 1);
        texture.UpdateData(BuildLevel(2), mipmap: 2);

        Sampler sampler = Track(new Sampler(device, SamplerState.NearestClamp));

        uint[] indices = [0u, 1u, 2u, 0u, 2u, 3u];
        IndexBuffer indexBuffer = Track(new IndexBuffer(device, (uint)(indices.Length * sizeof(uint)), IndexBufferFormat.UInt32, MemoryMarshal.AsBytes(indices.AsSpan())));
        _indexArray = Track(new IndexArray(device, indexBuffer, 0, (uint)indices.Length));

        VertexFormat vertexFormat = new(
            new VertexAttribute(0, "POSITION", 0, DataFormat.R32G32Float, 0, 16),
            new VertexAttribute(1, "TEXCOORD", 0, DataFormat.R32G32Float, 8, 16));

        // Two shader programs sample the same texture at a fixed LOD, so magnification never matters and each cell lands
        // on a chosen level regardless of its footprint.
        ShaderProgram baseProgram = Program(device, MipVertexShader, MipPixelShader(BaseLod));
        ShaderProgram coarseProgram = Program(device, MipVertexShader, MipPixelShader(CoarseLod));

        _pipelines =
        [
            (Pipeline(device, baseProgram, vertexFormat, RenderPrimitive.Triangles, NoCulling, NoDepth), BaseLod),
            (Pipeline(device, coarseProgram, vertexFormat, RenderPrimitive.Triangles, NoCulling, NoDepth), CoarseLod)
        ];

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
            ShaderProgram cellProgram = index == 0 ? baseProgram : coarseProgram;
            UniformSet set = Track(new UniformSet(
                device,
                [new BoundUniform(0, texture, sampler)],
                cellProgram,
                0));

            _cells[index] = (array, set);
        }
    }

    public override string Name => SceneName;

    public static MipmapScene Create(RenderingDevice device) => new(device);

    public override void AssertLayout(RenderedImage image)
    {
        // Left cell: base level. Its four quadrants are the level-0 colors.
        PixelAssert.Matches(image, 32, 64, 220, 40, 40, "base-level top-left quadrant");
        PixelAssert.Matches(image, 96, 64, 40, 200, 60, "base-level top-right quadrant");
        PixelAssert.Matches(image, 32, 192, 50, 80, 220, "base-level bottom-left quadrant");
        PixelAssert.Matches(image, 96, 192, 230, 200, 60, "base-level bottom-right quadrant");

        // Right cell: the explicit LOD bias selects the 1x1 level, whose single blue fills the whole cell, proving the
        // mip chain and the per-level uploads both reached the sampler.
        PixelAssert.Matches(image, 128, 64, 50, 80, 220, "coarsest-level color");
        PixelAssert.Matches(image, 192, 128, 50, 80, 220, "coarsest-level color");
        PixelAssert.Matches(image, 226, 192, 50, 80, 220, "coarsest-level color");
    }

    public override void Draw(RenderingDevice device, int width, int height)
    {
        long drawList = device.DrawListBeginForScreen(0, new ClearColor(0.05f, 0.06f, 0.12f, 1.0f));
        device.DrawListSetViewport(drawList, 0, 0, width, height);
        device.DrawListBindIndexArray(drawList, _indexArray);

        for (int index = 0; index < _cells.Length; index++)
        {
            (VertexArray vertexArray, UniformSet uniformSet) = _cells[index];

            device.DrawListBindRenderPipeline(drawList, _pipelines[index].Pipeline);
            device.DrawListBindVertexArray(drawList, vertexArray);
            device.DrawListBindUniformSet(drawList, uniformSet, 0);
            device.DrawListDrawIndexed(drawList, _indexArray.IndexCount);
        }

        device.DrawListEnd();
    }

    /// <summary>Solid level color: level 0 mixes four quadrants, the coarser levels collapse them to a flat average.</summary>
    private static byte[] BuildLevel(int level)
    {
        int size = Math.Max(1, TextureSize >> level);
        (byte Red, byte Green, byte Blue)[] quadrants = [(220, 40, 40), (40, 200, 60), (50, 80, 220), (230, 200, 60)];
        (byte Red, byte Green, byte Blue) flat = level switch
        {
            0 => (0, 0, 0),
            1 => (135, 130, 145),
            _ => (50, 80, 220)
        };

        byte[] pixels = new byte[size * size * 4];

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                (byte red, byte green, byte blue) = level == 0
                    ? quadrants[((y * 2 / size) * 2) + (x * 2 / size)]
                    : flat;
                int offset = ((y * size) + x) * 4;
                pixels[offset + 0] = red;
                pixels[offset + 1] = green;
                pixels[offset + 2] = blue;
                pixels[offset + 3] = 255;
            }
        }

        return pixels;
    }

    private static readonly ShaderSource MipVertexShader = new(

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

    private static ShaderSource MipPixelShader(float lod)
    {
        string value = lod.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);

        return new ShaderSource($$"""
            Texture2D u_texture : register(t0);
            SamplerState u_sampler : register(s0);

            float4 main(float4 position : SV_Position, float2 texcoord : TEXCOORD0) : SV_Target
            {
                return u_texture.SampleLevel(u_sampler, texcoord, {{value}});
            }
            """);
    }
}
