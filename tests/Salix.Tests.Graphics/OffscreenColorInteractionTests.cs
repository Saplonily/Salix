using System.Runtime.InteropServices;
using System.Text;

namespace Salix.Tests.Graphics;

[TestClass]
[GraphicsEnvironment]
public sealed class OffscreenColorInteractionTests
{
    private const int Width = 13;
    private const int Height = 9;

    [TestMethod]
    [DynamicData(nameof(BackendCases.All), typeof(BackendCases))]
    public void ReadColor_MixedMrtBlendsInLinearSpaceAndOnlyEncodesSrgbRgb(string backend)
    {
        using BackendSession session = BackendSession.Start(backend, 64, 64);
        RenderingDevice device = session.Device;
        using Texture2D linear = OffscreenDraw.Attachment(device, Width, Height);
        using Texture2D srgb = OffscreenDraw.Attachment(device, Width, Height, DataFormat.R8G8B8A8Srgb);
        using Framebuffer framebuffer = new(device, [linear, srgb]);
        using Shader vertex = new(device, ShaderStage.Vertex,
            SpirvCompiler.Compile(VertexSource.Hlsl, ShaderStage.Vertex));
        using Shader fragment = new(device, ShaderStage.Fragment,
            SpirvCompiler.Compile(BlendFragment.Hlsl, ShaderStage.Fragment));
        using ShaderProgram program = new(device, vertex, fragment);
        VertexFormat vertexFormat = new(new VertexAttribute(0, "POSITION", 0, DataFormat.R32G32B32Float, 0, 12));
        ReadOnlySpan<byte> vertexData = MemoryMarshal.AsBytes(OversizedTriangle);
        using VertexBuffer buffer = new(device, (uint)vertexData.Length, vertexData);
        using VertexArray triangle = new(device, 3, vertexFormat, [buffer]);
        var sourceOver = new PipelineColorBlendAttachment(EnableBlend: true);
        using RenderPipeline pipeline = new(device, program, framebuffer.Format, vertexFormat,
            RenderPrimitive.Triangles, new PipelineRasterizationState(CullMode: PolygonCullMode.Disabled),
            new PipelineMultisampleState(), new PipelineDepthStencilState(EnableDepthTest: false, EnableDepthWrite: false),
            new PipelineColorBlendState { Attachments = [sourceOver, sourceOver] });

        long list = OffscreenDraw.Begin(device, framebuffer, [new ClearColor(1, 0, 0, 0.25f), new ClearColor(0, 1, 1, 0.25f)]);
        try
        {
            device.DrawListSetViewport(list, 0, 0, Width, Height);
            device.DrawListSetScissor(list, 3, 2, 5, 4);
            device.DrawListBindRenderPipeline(list, pipeline);
            device.DrawListBindVertexArray(list, triangle);
            device.DrawListDraw(list);
        }
        finally
        {
            device.DrawListEnd();
        }

        byte[] linearPixels = framebuffer.ReadColor(0);
        byte[] srgbPixels = framebuffer.ReadColor(1);
        Assert.AreEqual(Width * Height * 4, linearPixels.Length);
        Assert.AreEqual(Width * Height * 4, srgbPixels.Length);

        // Source-over in linear space yields (0.75, 0.125, 0.1875, 0.4375) and (0.375, 0.625, 0.5, 0.625).
        // Only the second attachment applies the sRGB transfer function, and only to RGB.
        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                bool blended = x is >= 3 and < 8 && y is >= 2 and < 6;
                OffscreenDraw.Pixel(linearPixels, Width, x, y, blended ? (191, 32, 48, 112) : (255, 0, 0, 64),
                    tolerance: 2, context: "Linear attachment");
                OffscreenDraw.Pixel(srgbPixels, Width, x, y, blended ? (165, 207, 188, 159) : (0, 255, 255, 64),
                    tolerance: 2, context: "sRGB attachment");
            }
        }
    }

    [TestMethod]
    [DynamicData(nameof(BackendCases.All), typeof(BackendCases))]
    public void MrtBlend_UsesTheBlendStateForEachAttachment(string backend)
    {
        using BackendSession session = BackendSession.Start(backend, 64, 64);
        RenderingDevice device = session.Device;
        using Texture2D disabled = OffscreenDraw.Attachment(device, Width, Height);
        using Texture2D enabled = OffscreenDraw.Attachment(device, Width, Height);
        using Framebuffer framebuffer = new(device, [disabled, enabled]);
        using OffscreenDraw geometry = new(device, MrtBlendFragment);
        VertexArray triangle = geometry.Rectangle(-1, 1, -1, 1);
        PipelineColorBlendAttachment sourceOver = new(EnableBlend: true);
        RenderPipeline CreatePipeline() => new(device, geometry.Program, framebuffer.Format, geometry.VertexFormat,
            RenderPrimitive.Triangles, new PipelineRasterizationState(CullMode: PolygonCullMode.Disabled),
            new PipelineMultisampleState(), new PipelineDepthStencilState(EnableDepthTest: false, EnableDepthWrite: false),
            new PipelineColorBlendState { Attachments = [new PipelineColorBlendAttachment(), sourceOver] });
        if (!device.Capabilities.SupportsIndependentBlend)
        {
            Assert.ThrowsExactly<SalixBackendException>(() => CreatePipeline());
            return;
        }
        using RenderPipeline pipeline = CreatePipeline();

        long list = OffscreenDraw.Begin(device, framebuffer,
            [new ClearColor(1, 0, 0, 1), new ClearColor(0, 0, 1, 1)]);
        try
        {
            geometry.Draw(list, pipeline, triangle, Width, Height);
        }
        finally
        {
            device.DrawListEnd();
        }

        OffscreenDraw.Pixel(framebuffer.ReadColor(0), Width, 6, 4, (0, 255, 0, 128), tolerance: 1);
        OffscreenDraw.Pixel(framebuffer.ReadColor(1), Width, 6, 4, (0, 128, 127, 255), tolerance: 1);
    }

    [TestMethod]
    [DynamicData(nameof(BackendCases.All), typeof(BackendCases))]
    public void ResolveColorTo_UniformSrgbColorReadsBackFromMipZero(string backend)
    {
        const DataFormat format = DataFormat.R8G8B8A8Srgb;
        using BackendSession session = BackendSession.Start(backend, 64, 64);
        RenderingDevice device = session.Device;
        using Texture2D multisampled = OffscreenDraw.Attachment(device, Width, Height, format, TextureSamples.Samples4);
        using Texture2D mipmapped = new(device, new TextureFormat(format, Width, Height, Mipmaps: 2,
            Usage: TextureUsageBits.ColorAttachment | TextureUsageBits.CanUpdate));
        byte[] coarseMip = new byte[(Width >> 1) * (Height >> 1) * 4];
        Array.Fill(coarseMip, (byte)17);
        mipmapped.UpdateData(coarseMip, mipmap: 1);
        using Framebuffer source = new(device, [multisampled]);
        using Framebuffer destination = new(device, [mipmapped]);
        using OffscreenDraw geometry = new(device, ResolveFragment);
        VertexArray triangle = geometry.Vertices(OversizedTriangle);
        RenderPipeline pipeline = geometry.Pipeline(source, samples: TextureSamples.Samples4);

        OffscreenDraw.Begin(device, destination, [new ClearColor(0, 1, 0, 1)]);
        device.DrawListEnd();
        long list = OffscreenDraw.Begin(device, source, [OffscreenDraw.Black]);
        try
        {
            geometry.Draw(list, pipeline, triangle, Width, Height);
        }
        finally
        {
            device.DrawListEnd();
        }

        source.ResolveColorTo(destination);
        byte[] pixels = destination.ReadColor();
        Assert.AreEqual(Width * Height * 4, pixels.Length);

        // All four samples carry (0.125, 0.5, 0.75, 0.375), so resolve keeps the uniform color and readback retains its encoding.
        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                OffscreenDraw.Pixel(pixels, Width, x, y, (99, 188, 225, 96), tolerance: 1);
            }
        }
    }

    [TestMethod]
    [DynamicData(nameof(BackendCases.SrgbFormats), typeof(BackendCases))]
    public void ResolveColorTo_SrgbPartialCoverageAveragesInLinearSpace(string backend, DataFormat format)
    {
        using BackendSession session = BackendSession.Start(backend, 64, 64);
        RenderingDevice device = session.Device;
        using Texture2D multisampled = OffscreenDraw.Attachment(device, Width, Height, format, TextureSamples.Samples4);
        using Texture2D resolved = OffscreenDraw.Attachment(device, Width, Height, format);
        using Texture2D guard = OffscreenDraw.Attachment(device, Width, Height);
        using Framebuffer source = new(device, [multisampled]);
        using Framebuffer destination = new(device, [guard, resolved]);
        OffscreenDraw.Begin(device, destination, [new ClearColor(1, 0, 0, 0), OffscreenDraw.Black]);
        device.DrawListEnd();
        using OffscreenDraw geometry = new(device, new ShaderSource("float4 main() : SV_Target { return float4(1, 0, 1, 1); }"));
        // Odd framebuffer dimensions put the diagonal through pixel interiors without fixing a sample pattern.
        VertexArray triangle = geometry.Vertices([-1, 1, 0.5f, 1, 1, 0.5f, -1, -1, 0.5f]);
        RenderPipeline pipeline = geometry.Pipeline(source, samples: TextureSamples.Samples4);
        long list = OffscreenDraw.Begin(device, source, [new ClearColor(0, 1, 1, 0)]);
        geometry.Draw(list, pipeline, triangle, Width, Height);
        device.DrawListEnd();
        source.ResolveColorTo(destination, destinationColorAttachmentIndex: 1);

        OffscreenDraw.Pixel(destination.ReadColor(0), Width, 1, 1, (255, 0, 0, 0));
        byte[] pixels = destination.ReadColor(1);
        OffscreenDraw.Pixel(pixels, Width, 1, 1, (255, 0, 255, 255));
        OffscreenDraw.Pixel(pixels, Width, 11, 7, (0, 255, 255, 0));
        int partial = 0;
        for (int y = 1; y < Height - 1; y++)
        {
            for (int x = 1; x < Width - 1; x++)
            {
                int alpha = pixels[(y * Width + x) * 4 + 3];
                if (alpha is 0 or 255)
                {
                    continue;
                }

                partial++;
                // Alpha is linear and reveals the number of covered samples independently of the hardware pattern.
                int covered = (int)Math.Round(alpha * 4.0 / 255);
                double coverage = covered / 4.0;
                OffscreenDraw.Pixel(pixels, Width, x, y,
                    (EncodeSrgb(coverage), EncodeSrgb(1 - coverage), 255, (int)Math.Round(255 * coverage)), tolerance: 1);
            }
        }
        Assert.IsGreaterThan(0, partial);
    }

    [TestMethod]
    [DynamicData(nameof(BackendCases.SampleCounts), typeof(BackendCases))]
    public void OffscreenSrgbTexture_ExposesRenderedBaseAndUploadedCoarseMip(string backend, TextureSamples samples)
    {
        const int size = 8;
        const DataFormat format = DataFormat.R8G8B8A8Srgb;
        using BackendSession session = BackendSession.Start(backend, 64, 64);
        RenderingDevice device = session.Device;
        using Texture2D texture = new(device, new TextureFormat(format, size, size, Mipmaps: 2,
            Usage: TextureUsageBits.ColorAttachment | TextureUsageBits.Sampling | TextureUsageBits.CanUpdate));
        using Texture2D? multisampled = samples == TextureSamples.Samples1 ? null : OffscreenDraw.Attachment(device, size, size, format, samples);
        using Framebuffer target = new(device, [texture]);
        using Framebuffer? source = multisampled is null ? null : new Framebuffer(device, [multisampled]);
        byte[] mip = new byte[4 * 4 * 4];
        for (int y = 0; y < 4; y++)
        {
            for (int x = 0; x < 4; x++)
            {
                int offset = (y * 4 + x) * 4;
                mip[offset] = (byte)(y < 2 ? 188 : 0);
                mip[offset + 1] = (byte)(x < 2 ? 0 : 137);
                mip[offset + 3] = 64;
            }
        }
        texture.UpdateData(mip, mipmap: 1);

        OffscreenDraw.Begin(device, source ?? target, [new ClearColor(0, 0, 1, 0.5f)]);
        device.DrawListEnd();
        if (source is not null)
        {
            source.ResolveColorTo(target);
        }
        OffscreenDraw.Pixel(target.ReadColor(), size, 3, 5, (0, 0, 255, 128), tolerance: 1);

        using Texture2D linear = OffscreenDraw.Attachment(device, size, size);
        using Framebuffer output = new(device, [linear]);
        using var quad = new TextureSamplingTests.TextureQuad(device, texture, output.Format, fragmentSource: SampleExplicitMip);
        long pass = OffscreenDraw.Begin(device, output, [OffscreenDraw.Black]);
        quad.DrawQuad(device, pass, size, size);
        device.DrawListEnd();

        // The left half samples mip 0. The right half remaps the complete CPU-authored mip 1 into half the output.
        byte[] pixels = output.ReadColor();
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                OffscreenDraw.Pixel(pixels, size, x, y, x < 4 ? (0, 0, 255, 128)
                    : (y < 4 ? 128 : 0, x >= 6 ? 64 : 0, 0, 64), tolerance: 1);
            }
        }
    }

    private static readonly ShaderSource SampleExplicitMip = new(

        """
        Texture2D tex : register(t0);
        SamplerState texSampler : register(s0);
        float4 main(float4 position : SV_Position, float2 uv : TEXCOORD0) : SV_Target
        {
            return tex.SampleLevel(texSampler, float2(frac(uv.x * 2.0), uv.y), uv.x >= 0.5 ? 1.0 : 0.0);
        }
        """);

    [TestMethod]
    [DynamicData(nameof(BackendCases.All), typeof(BackendCases))]
    public void CubeTexture_InitializesAllFacesAndUpdatesOnlyTheSelectedFace(string backend)
    {
        const int faceSize = 4;
        const int width = 6 * faceSize;
        const int height = faceSize;
        using BackendSession session = BackendSession.Start(backend, 64, 64);
        RenderingDevice device = session.Device;
        byte[][] colors = Enumerable.Range(0, 6).Select(i => new byte[] { (byte)(20 + 30 * i), 5, 70, 255 }).ToArray();
        byte[] initial = colors.SelectMany(PatternedFace).ToArray();
        TextureFormat format = new(DataFormat.R8G8B8A8Unorm, faceSize, faceSize, Type: TextureType.TextureCube);
        Assert.ThrowsExactly<SalixBackendException>(() =>
        {
            using TextureCube incomplete = new(device, format, PatternedFace(colors[0]));
        });
        using TextureCube cube = new(device, format, initial);
        using Texture2D color = OffscreenDraw.Attachment(device, width, height);
        using Framebuffer output = new(device, [color]);
        using var quad = new TextureSamplingTests.TextureQuad(device, cube, output.Format, fragmentSource: SampleCubeFaces);
        DrawAndAssert();
        colors[2] = [20, 90, 180, 128];
        cube.UpdateData(PatternedFace(colors[2]), layer: 2);
        DrawAndAssert();

        void DrawAndAssert()
        {
            long pass = OffscreenDraw.Begin(device, output, [OffscreenDraw.Black]);
            quad.DrawQuad(device, pass, width, height);
            device.DrawListEnd();
            byte[] pixels = output.ReadColor();
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    byte[] face = colors[x / faceSize];
                    OffscreenDraw.Pixel(pixels, width, x, y, (face[0], face[1] + 32 * (x % faceSize), face[2] + 24 * y, face[3]));
                }
            }
        }

        static byte[] PatternedFace(byte[] rgba)
        {
            byte[] pixels = new byte[faceSize * faceSize * 4];
            for (int y = 0; y < faceSize; y++)
                for (int x = 0; x < faceSize; x++)
                {
                    int i = (y * faceSize + x) * 4;
                    pixels[i] = rgba[0];
                    pixels[i + 1] = (byte)(rgba[1] + 32 * x);
                    pixels[i + 2] = (byte)(rgba[2] + 24 * y);
                    pixels[i + 3] = rgba[3];
                }

            return pixels;
        }
    }

    [TestMethod]
    [DynamicData(nameof(BackendCases.All), typeof(BackendCases))]
    public void CubeTexture_LinearFilteringBlendsAcrossFaceBoundary(string backend)
    {
        const int faceSize = 4;
        using BackendSession session = BackendSession.Start(backend, 64, 64);
        RenderingDevice device = session.Device;
        byte[] data = new byte[6 * faceSize * faceSize * 4];
        for (int pixel = 0; pixel < data.Length / 4; pixel++)
        {
            int face = pixel / (faceSize * faceSize);
            data[pixel * 4] = face == 0 ? (byte)255 : (byte)0;
            data[pixel * 4 + 2] = face == 4 ? (byte)255 : (byte)0;
            data[pixel * 4 + 3] = 255;
        }

        using TextureCube cube = new(device, new TextureFormat(DataFormat.R8G8B8A8Unorm, faceSize, faceSize,
            Type: TextureType.TextureCube), data);
        using Texture2D color = OffscreenDraw.Attachment(device, 1, 1);
        using Framebuffer output = new(device, [color]);
        using var quad = new TextureSamplingTests.TextureQuad(device, cube, output.Format, fragmentSource: SampleCubeEdge,
            samplerState: new SamplerState(SamplerFilter.Linear, SamplerFilter.Linear, SamplerFilter.Nearest));
        long pass = OffscreenDraw.Begin(device, output, [OffscreenDraw.Black]);
        quad.DrawQuad(device, pass, 1, 1);
        device.DrawListEnd();
        OffscreenDraw.Pixel(output.ReadColor(), 1, 0, 0, (128, 0, 128, 255), tolerance: 1);
    }

    [TestMethod]
    [DynamicData(nameof(BackendCases.All), typeof(BackendCases))]
    public void Texture3D_SamplesEachDepthSliceAndUpdatesTheVolume(string backend)
    {
        const int size = 4;
        byte[] initial = Slice([255, 0, 0, 255], [0, 255, 0, 255]);
        using BackendSession session = BackendSession.Start(backend, 64, 64);
        RenderingDevice device = session.Device;
        using Texture3D texture = new(device, new TextureFormat(DataFormat.R8G8B8A8Unorm, size, size, Depth: 2,
            Type: TextureType.Texture3D), initial);
        using Texture2D output = OffscreenDraw.Attachment(device, size * 2, size);
        using Framebuffer framebuffer = new(device, [output]);
        using TextureSamplingTests.TextureQuad quad = new(device, texture, framebuffer.Format,
            fragmentSource: SampleTexture3D);

        DrawAndAssert((255, 0, 0, 255), (0, 255, 0, 255));

        texture.UpdateData(Slice([0, 0, 255, 255], [255, 255, 0, 255]));
        DrawAndAssert((0, 0, 255, 255), (255, 255, 0, 255));

        void DrawAndAssert((int R, int G, int B, int A) first, (int R, int G, int B, int A) second)
        {
            long list = OffscreenDraw.Begin(device, framebuffer, [OffscreenDraw.Black]);
            quad.DrawQuad(device, list, output.Width, output.Height);
            device.DrawListEnd();
            byte[] pixels = framebuffer.ReadColor();
            OffscreenDraw.Pixel(pixels, output.Width, 1, 1, first);
            OffscreenDraw.Pixel(pixels, output.Width, output.Width - 2, 1, second);
        }

        static byte[] Slice(byte[] first, byte[] second)
        {
            byte[] data = new byte[size * size * 2 * 4];
            for (int layer = 0; layer < 2; layer++)
            {
                byte[] color = layer == 0 ? first : second;
                for (int pixel = 0; pixel < size * size; pixel++)
                {
                    color.CopyTo(data, (layer * size * size + pixel) * 4);
                }
            }

            return data;
        }
    }

    [TestMethod]
    [DynamicData(nameof(BackendCases.All), typeof(BackendCases))]
    public void Texture2DArray_SamplesAndUpdatesIndividualLayers(string backend)
    {
        const int size = 4;
        byte[] initial = Layer([255, 0, 0, 255], [0, 255, 0, 255]);
        using BackendSession session = BackendSession.Start(backend, 64, 64);
        RenderingDevice device = session.Device;
        using Texture2DArray texture = new(device, new TextureFormat(DataFormat.R8G8B8A8Unorm, size, size,
            ArrayLayers: 2, Type: TextureType.Texture2DArray), initial);
        using Texture2D output = OffscreenDraw.Attachment(device, size * 2, size);
        using Framebuffer framebuffer = new(device, [output]);
        using TextureSamplingTests.TextureQuad quad = new(device, texture, framebuffer.Format,
            fragmentSource: SampleTexture2DArray);

        DrawAndAssert((255, 0, 0, 255), (0, 255, 0, 255));

        texture.UpdateData(Layer([0, 0, 255, 255]), layer: 0);
        DrawAndAssert((0, 0, 255, 255), (0, 255, 0, 255));

        void DrawAndAssert((int R, int G, int B, int A) first, (int R, int G, int B, int A) second)
        {
            long list = OffscreenDraw.Begin(device, framebuffer, [OffscreenDraw.Black]);
            quad.DrawQuad(device, list, output.Width, output.Height);
            device.DrawListEnd();
            byte[] pixels = framebuffer.ReadColor();
            OffscreenDraw.Pixel(pixels, output.Width, 1, 1, first);
            OffscreenDraw.Pixel(pixels, output.Width, output.Width - 2, 1, second);
        }

        static byte[] Layer(byte[] first, byte[]? second = null)
        {
            int layerCount = second is null ? 1 : 2;
            byte[] data = new byte[size * size * 4 * layerCount];
            for (int layer = 0; layer < layerCount; layer++)
            {
                byte[] color = layer == 0 ? first : second!;
                for (int pixel = 0; pixel < size * size; pixel++)
                {
                    color.CopyTo(data, (layer * size * size + pixel) * 4);
                }
            }

            return data;
        }
    }

    private static readonly ShaderSource SampleCubeEdge = new(

        """
        TextureCube tex : register(t0);
        SamplerState texSampler : register(s0);
        float4 main() : SV_Target { return tex.SampleLevel(texSampler, float3(1, 0, 1), 0); }
        """);

    private static readonly ShaderSource SampleCubeFaces = new(

        """
        TextureCube tex : register(t0);
        SamplerState texSampler : register(s0);
        float4 main(float4 position : SV_Position, float2 uv : TEXCOORD0) : SV_Target
        {
            const float3 normals[6] = { float3(1,0,0), float3(-1,0,0), float3(0,1,0), float3(0,-1,0), float3(0,0,1), float3(0,0,-1) };
            const float3 right[6] = { float3(0,0,-1), float3(0,0,1), float3(1,0,0), float3(1,0,0), float3(1,0,0), float3(-1,0,0) };
            const float3 down[6] = { float3(0,-1,0), float3(0,-1,0), float3(0,0,1), float3(0,0,-1), float3(0,-1,0), float3(0,-1,0) };
            int face = int(uv.x * 6.0);
            float2 local = 2.0 * float2(frac(uv.x * 6.0), uv.y) - 1.0;
            return tex.SampleLevel(texSampler, normals[face] + local.x * right[face] + local.y * down[face], 0.0);
        }
        """);

    private static int EncodeSrgb(double linear)
        => (int)Math.Round(255 * (linear <= 0.0031308 ? 12.92 * linear : 1.055 * Math.Pow(linear, 1 / 2.4) - 0.055));

    private static ReadOnlySpan<float> OversizedTriangle => [-1, -1, 0.5f, 3, -1, 0.5f, -1, 3, 0.5f];

    private static readonly ShaderSource VertexSource = new(

        "float4 main(float3 position : POSITION0) : SV_Position { return float4(position, 1); }");

    private static readonly ShaderSource BlendFragment = new(

        """
        struct Colors { float4 linearColor : SV_Target0; float4 srgbColor : SV_Target1; };
        Colors main()
        {
            Colors output;
            output.linearColor = float4(0, 0.5, 0.75, 0.25);

            output.srgbColor = float4(0.75, 0.25, 0, 0.5);
            return output;
        }
        """);

    private static readonly ShaderSource MrtBlendFragment = new(

        "struct Colors { float4 first : SV_Target0; float4 second : SV_Target1; }; Colors main() { Colors output; output.first = float4(0, 1, 0, 0.5); output.second = output.first; return output; }");

    private static readonly ShaderSource SampleTexture3D = new(

        "Texture3D tex : register(t0); SamplerState texSampler : register(s0); float4 main(float4 position : SV_Position, float2 uv : TEXCOORD0) : SV_Target { return tex.SampleLevel(texSampler, float3(uv, uv.x < 0.5 ? 0.25 : 0.75), 0); }");

    private static readonly ShaderSource SampleTexture2DArray = new(

        "Texture2DArray tex : register(t0); SamplerState texSampler : register(s0); float4 main(float4 position : SV_Position, float2 uv : TEXCOORD0) : SV_Target { return tex.SampleLevel(texSampler, float3(frac(uv.x * 2.0), uv.y, uv.x < 0.5 ? 0 : 1), 0); }");

    private static readonly ShaderSource ResolveFragment = new(

        "float4 main() : SV_Target { return float4(0.125, 0.5, 0.75, 0.375); }");
}
