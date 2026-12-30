using System.Runtime.InteropServices;

namespace Salix.Tests.Graphics;

/// <summary>
/// Sampler scene: a 3x3 grid of cells that all draw the same 4x4 striped texture, each with a different sampler state.
/// The upper two rows sample with texture coordinates in -1..2, so they cover the four stripes inside 0..1 and reveal
/// filtering and wrapping on both borders: clamp keeps the edge stripe, repeat continues with the next stripe, and
/// mirrored repeat folds back, so the three wrapping modes produce three different colors on both borders. The last row
/// varies only the U axis to isolate per-axis wrapping, showing that U and V are applied independently.
/// </summary>
internal sealed class SamplerScene : VisualScene
{
    public const string SceneName = "sampler";

    private const int TextureSize = 4;
    private const float MinimumUv = -1.0f;
    private const float MaximumUv = 2.0f;

    // The last two cells wrap only U differently and clamp V, so the whole frame for them depends on the U wrap mode.
    private const float PerAxisVerticalUv = 0.5f;

    private static readonly SamplerState[] Configurations =
    [
        new(MagnificationFilter: SamplerFilter.Nearest, MinificationFilter: SamplerFilter.Nearest, MipmapFilter: SamplerFilter.Nearest),
        new(MagnificationFilter: SamplerFilter.Linear, MinificationFilter: SamplerFilter.Linear, MipmapFilter: SamplerFilter.Nearest),
        new(MagnificationFilter: SamplerFilter.Nearest, MinificationFilter: SamplerFilter.Nearest, MipmapFilter: SamplerFilter.Nearest, RepeatU: SamplerRepeatMode.Repeat, RepeatV: SamplerRepeatMode.Repeat),
        new(MagnificationFilter: SamplerFilter.Linear, MinificationFilter: SamplerFilter.Linear, MipmapFilter: SamplerFilter.Nearest, RepeatU: SamplerRepeatMode.Repeat, RepeatV: SamplerRepeatMode.Repeat),
        new(MagnificationFilter: SamplerFilter.Nearest, MinificationFilter: SamplerFilter.Nearest, MipmapFilter: SamplerFilter.Nearest, RepeatU: SamplerRepeatMode.MirroredRepeat, RepeatV: SamplerRepeatMode.MirroredRepeat),
        new(MagnificationFilter: SamplerFilter.Linear, MinificationFilter: SamplerFilter.Linear, MipmapFilter: SamplerFilter.Nearest, RepeatU: SamplerRepeatMode.MirroredRepeat, RepeatV: SamplerRepeatMode.MirroredRepeat),
        new(MagnificationFilter: SamplerFilter.Nearest, MinificationFilter: SamplerFilter.Nearest, MipmapFilter: SamplerFilter.Nearest, RepeatU: SamplerRepeatMode.Repeat, RepeatV: SamplerRepeatMode.ClampToEdge),
        new(MagnificationFilter: SamplerFilter.Nearest, MinificationFilter: SamplerFilter.Nearest, MipmapFilter: SamplerFilter.Nearest, RepeatU: SamplerRepeatMode.ClampToEdge, RepeatV: SamplerRepeatMode.Repeat)
    ];

    /// <summary>Rows in the grid: enough for <see cref="Configurations"/> in three columns.</summary>
    private const int RowCount = 3;

    private readonly RenderPipeline _pipeline;
    private readonly IndexArray _indexArray;
    private readonly (VertexArray VertexArray, UniformSet UniformSet)[] _cells;

    private SamplerScene(RenderingDevice device)
    {
        Texture2D texture = Track(new Texture2D(device, TextureSize, TextureSize, DataFormat.R8G8B8A8Srgb, BuildStripeTexture()));

        uint[] indices = [0u, 1u, 2u, 0u, 2u, 3u];
        IndexBuffer indexBuffer = Track(new IndexBuffer(device, (uint)(indices.Length * sizeof(uint)), IndexBufferFormat.UInt32, MemoryMarshal.AsBytes(indices.AsSpan())));
        _indexArray = Track(new IndexArray(device, indexBuffer, 0, (uint)indices.Length));

        VertexFormat vertexFormat = new(
            new VertexAttribute(0, "POSITION", 0, DataFormat.R32G32Float, 0, 16),
            new VertexAttribute(1, "TEXCOORD", 0, DataFormat.R32G32Float, 8, 16));

        ShaderProgram program = Program(device, QuadrantScene.TexturedQuadVertexShader, QuadrantScene.TexturedPixelShader);
        _pipeline = Pipeline(device, program, vertexFormat, RenderPrimitive.Triangles, NoCulling, NoDepth);

        _cells = new (VertexArray, UniformSet)[Configurations.Length];

        for (int index = 0; index < Configurations.Length; index++)
        {
            Sampler sampler = Track(new Sampler(device, Configurations[index]));
            byte[] vertices = BuildCellVertices(index % 3, index / 3);
            VertexBuffer vertexBuffer = Track(new VertexBuffer(device, (uint)vertices.Length, vertices));
            VertexArray vertexArray = Track(new VertexArray(device, 4, vertexFormat, [vertexBuffer]));
            UniformSet uniformSet = Track(new UniformSet(
                device,
                [new BoundUniform(0, texture, sampler)],
                program,
                0));

            _cells[index] = (vertexArray, uniformSet);
        }
    }

    public override string Name => SceneName;

    public static SamplerScene Create(RenderingDevice device) => new(device);

    public override void AssertLayout(RenderedImage image)
    {
        for (int index = 0; index < _cells.Length; index++)
        {
            int column = index % 3;
            int row = index / 3;

            // Every sampler state must reproduce the four stripes inside the texture.
            AssertStripe(image, column, row, u: 0.125f, 0.5f, 'R', $"first stripe of sampler cell {index}");
            AssertStripe(image, column, row, u: 0.375f, 0.5f, 'G', $"second stripe of sampler cell {index}");
            AssertStripe(image, column, row, u: 0.625f, 0.5f, 'B', $"third stripe of sampler cell {index}");
            AssertStripe(image, column, row, u: 0.875f, 0.5f, 'Y', $"fourth stripe of sampler cell {index}");
        }

        // Outside 0..1 the wrapping modes disagree: on the left border clamp keeps the first stripe, repeat continues
        // with the second, and mirrored repeat folds to the third. The right border mirrors that pattern.
        AssertBorder(image, cell: 0, u: -0.6f, 'R', "clamp-to-edge sampler");
        AssertBorder(image, cell: 2, u: -0.6f, 'G', "repeat sampler");
        AssertBorder(image, cell: 4, u: -0.6f, 'B', "mirrored-repeat sampler");

        AssertBorder(image, cell: 0, u: 1.6f, 'Y', "clamp-to-edge sampler");
        AssertBorder(image, cell: 2, u: 1.6f, 'B', "repeat sampler");
        AssertBorder(image, cell: 4, u: 1.6f, 'G', "mirrored-repeat sampler");

        // Per-axis wrapping: the last two cells wrap the two axes differently. Away from the horizontal texture edges
        // both cells look identical; at the left border the U axis decides. Cell 6 repeats U, so its left border shows
        // the second stripe; cell 7 clamps U, so its left border keeps the first stripe.
        AssertBorder(image, cell: 6, u: -0.6f, 'G', "repeat-U / clamp-V sampler");
        AssertBorder(image, cell: 7, u: -0.6f, 'R', "clamp-U / repeat-V sampler");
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

    private static void AssertStripe(RenderedImage image, int column, int row, float u, float v, char expectedChannel, string description)
    {
        (int x, int y) = CellPixel(column, row, u, v);
        AssertChannel(image, x, y, expectedChannel, description);
    }

    private static void AssertBorder(RenderedImage image, int cell, float u, char expectedChannel, string description)
    {
        (int x, int y) = CellPixel(cell % 3, cell / 3, u, 0.5f);
        AssertChannel(image, x, y, expectedChannel, $"{description} outside the texture");
    }

    private static void AssertChannel(RenderedImage image, int x, int y, char expectedChannel, string description)
    {
        var (red, green, blue, _) = image.GetPixel(x, y);

        bool matches = expectedChannel switch
        {
            'R' => red > green && red > blue,
            'G' => green > red && green > blue,
            'B' => blue > red && blue > green,
            'Y' => red > blue + 60 && green > blue + 60,
            _ => throw new ArgumentOutOfRangeException(nameof(expectedChannel), expectedChannel, "Expected 'R', 'G', 'B' or 'Y'.")
        };

        Assert.IsTrue(matches, $"Pixel ({x}, {y}) of the {description} is ({red}, {green}, {blue}), expected {expectedChannel}.");
    }

    /// <summary>Maps texture coordinates of a cell to the center of the pixel that samples them.</summary>
    private static (int X, int Y) CellPixel(int column, int row, float u, float v)
    {
        (float left, float right, float top, float bottom) = CellRectangle(column, row);

        // The per-axis row maps u over -1..2 and keeps v centered, so only the U wrap mode changes the sampled color.
        bool perAxisRow = row == 2;
        float normalizedU = (u - MinimumUv) / (MaximumUv - MinimumUv);
        float normalizedV = perAxisRow ? 0.5f : (v - MinimumUv) / (MaximumUv - MinimumUv);
        float ndcX = left + (normalizedU * (right - left));
        float ndcY = top + (normalizedV * (bottom - top));

        return ((int)MathF.Round((ndcX + 1.0f) * 128.0f), (int)MathF.Round((1.0f - ndcY) * 128.0f));
    }

    private static (float Left, float Right, float Top, float Bottom) CellRectangle(int column, int row)
    {
        float left = -0.98f + (column * 0.66f);
        float top = 0.95f - (row * 0.66f);
        return (left, left + 0.64f, top, top - 0.6f);
    }

    private static byte[] BuildCellVertices(int column, int row)
    {
        (float left, float right, float top, float bottom) = CellRectangle(column, row);

        // The upper rows sample the full -1..2 square to reveal wrapping on both axes; the per-axis row samples -1..2 in
        // U but 0..1 in V, so vertical wrapping cannot interfere.
        bool perAxisRow = row == 2;

        return MemoryMarshal.AsBytes(new[]
        {
            left, top, MinimumUv, perAxisRow ? PerAxisVerticalUv : MinimumUv,
            right, top, MaximumUv, perAxisRow ? PerAxisVerticalUv : MinimumUv,
            right, bottom, MaximumUv, perAxisRow ? PerAxisVerticalUv : MaximumUv,
            left, bottom, MinimumUv, perAxisRow ? PerAxisVerticalUv : MaximumUv
        }.AsSpan()).ToArray();
    }

    /// <summary>4x4 RGBA texture, top row first: four vertical stripes in red, green, blue, and yellow.</summary>
    private static byte[] BuildStripeTexture()
    {
        (byte Red, byte Green, byte Blue)[] stripes = [(230, 40, 40), (40, 200, 60), (50, 80, 220), (230, 200, 60)];
        byte[] pixels = new byte[TextureSize * TextureSize * 4];

        for (int y = 0; y < TextureSize; y++)
        {
            for (int x = 0; x < TextureSize; x++)
            {
                (byte red, byte green, byte blue) = stripes[x];
                int offset = ((y * TextureSize) + x) * 4;
                pixels[offset + 0] = red;
                pixels[offset + 1] = green;
                pixels[offset + 2] = blue;
                pixels[offset + 3] = 255;
            }
        }

        return pixels;
    }
}
