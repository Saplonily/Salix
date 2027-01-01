using System.Numerics;
using System.Runtime.InteropServices;
using Salix.Resource;

namespace Salix.Tests.Graphics;

[TestClass]
[GraphicsEnvironment]
public sealed class OffscreenDrawCompositionTests
{
    private const int Width = 18;
    private const int Height = 12;

    [TestMethod]
    [DynamicData(nameof(BackendCases.SampleCounts), typeof(BackendCases))]
    public void SharedVertexCode_SupportsIndependentProgramsAfterInputIsOverwritten(string backend, TextureSamples samples)
    {
        using BackendSession session = BackendSession.Start(backend, 64, 64);
        RenderingDevice device = session.Device;
        using Texture2D color = OffscreenDraw.Attachment(device, Width, Height, samples: samples);
        using Texture2D depth = OffscreenDraw.Attachment(device, Width, Height, DataFormat.Depth24Stencil8, samples);
        using Framebuffer target = new(device, [color, depth]);
        ReadOnlySpan<byte> red = TestShaders.Package(PositionedVertex, RedFragment);
        ReadOnlySpan<byte> green = TestShaders.Package(PositionedVertex, GreenFragment);
        ShaderProgramLoader loader = new(device);
        byte[] code = new byte[Math.Max(red.Length, green.Length)];
        using ShaderProgram maskProgram = Load(red);
        using ShaderProgram shadeProgram = Load(green);
        using ShaderProgram secondMaskProgram = Load(red);
        Array.Clear(code);

        VertexFormat vertexFormat = new(new VertexAttribute(0, DataFormat.R32G32B32Float, 0, 12));
        ReadOnlySpan<float> positions = [-1, -1, 0.5f, 3, -1, 0.5f, -1, 3, 0.5f];
        ReadOnlySpan<byte> data = MemoryMarshal.AsBytes(positions);
        using VertexBuffer buffer = new(device, (uint)data.Length, data);
        using VertexArray array = new(device, 3, vertexFormat, [buffer]);
        using RenderPipeline mask = Pipeline(device, maskProgram, target, vertexFormat, samples, Stencil(new(CompareOperator.Always, PassOperation: StencilOperation.Replace)));
        using RenderPipeline shade = Pipeline(device, shadeProgram, target, vertexFormat, samples, Stencil(new(CompareOperator.Equal)));
        using RenderPipeline secondMask = Pipeline(device, secondMaskProgram, target, vertexFormat, samples,
            Stencil(new(CompareOperator.Always, PassOperation: StencilOperation.Replace)));

        long pass = OffscreenDraw.Begin(device, target, [OffscreenDraw.Black], InitialAction.Clear);
        device.DrawListSetStencilReference(pass, 5);
        device.DrawListSetScissor(pass, 2, 1, 7, 5);
        Draw(pass, mask);
        device.DrawListSetScissor(pass, 12, 7, 4, 3);
        Draw(pass, secondMask);
        device.DrawListEnd();

        pass = OffscreenDraw.Begin(device, target, [OffscreenDraw.Black], InitialAction.Keep);
        device.DrawListSetStencilReference(pass, 5);
        Draw(pass, shade);
        device.DrawListEnd();

        AssertRegion(Read(device, target, samples),
            (x, y) => (x is >= 2 and < 9 && y is >= 1 and < 6) || (x is >= 12 and < 16 && y is >= 7 and < 10),
            (0, 255, 0, 255));

        ShaderProgram Load(ReadOnlySpan<byte> package)
        {
            package.CopyTo(code);
            return loader.LoadFromBytes(code.AsSpan(0, package.Length));
        }

        void Draw(long list, RenderPipeline pipeline)
        {
            device.DrawListBindRenderPipeline(list, pipeline);
            device.DrawListBindVertexArray(list, array);
            device.DrawListDraw(list);
        }
    }

    [TestMethod]
    [DynamicData(nameof(BackendCases.All), typeof(BackendCases))]
    public void VertexInputs_UseSparseLocationsAcrossLayoutsSharingOneProgram(string backend)
    {
        using BackendSession session = BackendSession.Start(backend, 64, 64);
        RenderingDevice device = session.Device;
        using Texture2D color = OffscreenDraw.Attachment(device, Width, Height);
        using Framebuffer target = new(device, [color]);
        ShaderSource vertex = new("""
            float4 main([[vk::location(4)]] float2 position : POSITION,
                        [[vk::location(1)]] float shift : TEXCOORD0) : SV_Position
            {
                return float4(position.x + shift, position.y, 0.5, 1);
            }
            """);
        using ShaderProgram program = TestShaders.Load(device, vertex, RedFragment);
        ReadOnlySpan<float> vertices = [-1, -1, 0, 1, 3, -1, 0, 1, -1, 3, 0, 1];
        using VertexBuffer buffer = new(device, (uint)vertices.Length * sizeof(float), MemoryMarshal.AsBytes(vertices));

        AssertRegion(Draw(shiftOffset: 8), (_, _) => true, (255, 0, 0, 255));
        AssertRegion(Draw(shiftOffset: 12), (x, _) => x >= Width / 2, (255, 0, 0, 255));

        byte[] Draw(uint shiftOffset)
        {
            VertexFormat layout = new(
                new VertexAttribute(4, DataFormat.R32G32Float, 0, 16),
                new VertexAttribute(1, DataFormat.R32Float, shiftOffset, 16));
            using VertexArray array = new(device, 3, layout, [buffer]);
            using RenderPipeline pipeline = Pipeline(device, program, target, layout, TextureSamples.Samples1,
                new(EnableDepthTest: false, EnableDepthWrite: false));
            long pass = OffscreenDraw.Begin(device, target, [OffscreenDraw.Black]);
            device.DrawListBindRenderPipeline(pass, pipeline);
            device.DrawListBindVertexArray(pass, array);
            device.DrawListDraw(pass);
            device.DrawListEnd();
            return target.ReadColor();
        }
    }

    [TestMethod]
    [DynamicData(nameof(BackendCases.SampleCounts), typeof(BackendCases))]
    public void ProceduralDraw_UsesVertexIdWithoutAnArrayInAnOffscreenPass(string backend, TextureSamples samples)
    {
        using BackendSession session = BackendSession.Start(backend, 64, 64);
        RenderingDevice device = session.Device;
        using Texture2D color = OffscreenDraw.Attachment(device, Width, Height, samples: samples);
        using Framebuffer target = new(device, [color]);
        using ShaderProgram program = TestShaders.Load(device, ProceduralVertex, RedFragment);
        using RenderPipeline pipeline = Pipeline(device, program, target, new VertexFormat(), samples,
            new(EnableDepthTest: false, EnableDepthWrite: false));

        long pass = OffscreenDraw.Begin(device, target, [OffscreenDraw.Black]);
        device.DrawListSetViewport(pass, 2, 1, 12, 8);
        device.DrawListSetScissor(pass, 3, 2, 9, 7);
        device.DrawListBindRenderPipeline(pass, pipeline);
        device.DrawListDraw(pass, proceduralVertexCount: 3);
        device.DrawListEnd();

        AssertRegion(Read(device, target, samples), (x, y) => x is >= 3 and < 12 && y is >= 2 and < 9, (255, 0, 0, 255));
    }

    [TestMethod]
    [DynamicData(nameof(BackendCases.All), typeof(BackendCases))]
    public void ProceduralIndexedDraw_UsesAnIndexBufferCreatedBeforeAnyVertexArray(string backend)
    {
        using BackendSession session = BackendSession.Start(backend, 64, 64);
        RenderingDevice device = session.Device;
        // Keep the prefix and suffix in the same buffer. The drawn range starts at index 1.
        ReadOnlySpan<ushort> initial = [0, 0, 0, 2, 0];
        ReadOnlySpan<byte> data = MemoryMarshal.AsBytes(initial);
        using IndexBuffer buffer = new(device, (uint)data.Length, IndexBufferFormat.UInt16, data, isDynamic: true);
        ReadOnlySpan<ushort> update = [1];
        buffer.UpdateData(2 * sizeof(ushort), MemoryMarshal.AsBytes(update));
        using IndexArray array = new(device, buffer, sizeof(ushort), 3);
        using Texture2D color = OffscreenDraw.Attachment(device, Width, Height);
        using Framebuffer target = new(device, [color]);
        using ShaderProgram program = TestShaders.Load(device, ProceduralVertex, RedFragment);
        using RenderPipeline pipeline = Pipeline(device, program, target, new VertexFormat(), TextureSamples.Samples1,
            new(EnableDepthTest: false, EnableDepthWrite: false));

        long pass = OffscreenDraw.Begin(device, target, [OffscreenDraw.Black]);
        device.DrawListBindRenderPipeline(pass, pipeline);
        device.DrawListBindIndexArray(pass, array);
        device.DrawListDrawIndexed(pass, array.IndexCount);
        device.DrawListEnd();

        AssertRegion(target.ReadColor(), (_, _) => true, (255, 0, 0, 255));
    }

    [TestMethod]
    [DynamicData(nameof(BackendCases.IndexFormats), typeof(BackendCases))]
    public void DrawIndexed_SelectsSubrangesRelativeToTheBoundArrayForEachInstance(string backend, IndexBufferFormat format)
    {
        using BackendSession session = BackendSession.Start(backend, 64, 64);
        RenderingDevice device = session.Device;
        using Texture2D color = OffscreenDraw.Attachment(device, Width, Height);
        using Framebuffer target = new(device, [color]);
        ShaderSource vertex = new("""
            float4 main(float2 position : POSITION0, float2 offset : INSTANCE_OFFSET0) : SV_Position
            {
                return float4(position + offset, 0.5, 1);
            }
            """);
        using ShaderProgram program = TestShaders.Load(device, vertex, RedFragment);
        VertexFormat layout = new(
            new VertexAttribute(0, DataFormat.R32G32Float, 0, 8),
            new VertexAttribute(1, DataFormat.R32G32Float, 0, 8, VertexFrequency.Instance));
        using RenderPipeline pipeline = Pipeline(device, program, target, layout, TextureSamples.Samples1,
            new(EnableDepthTest: false, EnableDepthWrite: false));
        const float third = 1f / 3;
        ReadOnlySpan<float> positions = [-1, -1, -third, -1, -third, 0, -1, 0, third, -1, third, 0, 1, -1, 1, 0];
        ReadOnlySpan<float> offsets = [0, 0, 0, 1];
        using VertexBuffer vertices = new(device, (uint)positions.Length * sizeof(float), MemoryMarshal.AsBytes(positions));
        using VertexBuffer instances = new(device, (uint)offsets.Length * sizeof(float), MemoryMarshal.AsBytes(offsets));
        using VertexArray quads = new(device, 8, layout, [vertices, instances]);

        // Two elements precede the array. Guard triangles on either side of the selected quads paint the right third.
        uint[] indices = [6, 7, 4, 7, 5, 0, 1, 2, 0, 2, 3, 1, 4, 5, 1, 5, 2, 4, 6, 7];
        ReadOnlySpan<byte> bytes = format == IndexBufferFormat.UInt16
            ? MemoryMarshal.AsBytes(indices.Select(i => (ushort)i).ToArray().AsSpan())
            : MemoryMarshal.AsBytes(indices.AsSpan());
        uint stride = format == IndexBufferFormat.UInt16 ? (uint)sizeof(ushort) : sizeof(uint);
        using IndexBuffer buffer = new(device, (uint)bytes.Length, format, bytes);
        using IndexArray array = new(device, buffer, offsetInBytes: 2 * stride, indexCount: 15);

        long pass = OffscreenDraw.Begin(device, target, [OffscreenDraw.Black]);
        device.DrawListBindRenderPipeline(pass, pipeline);
        device.DrawListBindVertexArray(pass, quads);
        device.DrawListBindIndexArray(pass, array);
        device.DrawListDrawIndexed(pass, indexCount: 6, firstIndex: 3);
        device.DrawListDrawIndexed(pass, indexCount: 6, firstIndex: 9, instances: 2);
        device.DrawListEnd();

        AssertRegion(target.ReadColor(), (x, y) => x < Width / 3 ? y >= Height / 2 : x < 2 * Width / 3, (255, 0, 0, 255));
    }

    [TestMethod]
    [DynamicData(nameof(BackendCases.All), typeof(BackendCases))]
    public void DrawIndexed_RejectsOutOfArrayAndOverflowingRanges(string backend)
    {
        using BackendSession session = BackendSession.Start(backend, 64, 64);
        RenderingDevice device = session.Device;
        using Texture2D color = OffscreenDraw.Attachment(device, Width, Height);
        using Framebuffer target = new(device, [color]);
        using OffscreenDraw geometry = new(device);
        RenderPipeline pipeline = geometry.Pipeline(target);
        VertexArray vertices = geometry.Rectangle(-1, 1, -1, 1);
        ReadOnlySpan<ushort> indices = [0, 0, 1, 2, 3, 4, 5];
        using IndexBuffer buffer = new(device, (uint)indices.Length * sizeof(ushort), IndexBufferFormat.UInt16, MemoryMarshal.AsBytes(indices));
        using IndexArray array = new(device, buffer, offsetInBytes: sizeof(ushort), indexCount: 3);
        long list = OffscreenDraw.Begin(device, target, [OffscreenDraw.Black]);
        try
        {
            device.DrawListBindRenderPipeline(list, pipeline);
            device.DrawListBindVertexArray(list, vertices);
            device.DrawListBindIndexArray(list, array);
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => device.DrawListDrawIndexed(list, indexCount: 3, firstIndex: 1));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => device.DrawListDrawIndexed(list, indexCount: 3, firstIndex: uint.MaxValue));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => device.DrawListDrawIndexed(list, indexCount: uint.MaxValue, firstIndex: 1));
        }
        finally
        {
            device.DrawListEnd();
        }
    }

    [TestMethod]
    [DynamicData(nameof(BackendCases.All), typeof(BackendCases))]
    public void UniformBufferPartialUpdate_PreservesOtherChannelsBetweenDraws(string backend)
    {
        using BackendSession session = BackendSession.Start(backend, 64, 64);
        RenderingDevice device = session.Device;
        using Texture2D color = OffscreenDraw.Attachment(device, Width, Height);
        using Framebuffer target = new(device, [color]);
        using ShaderProgram program = TestShaders.Load(device, ProceduralVertex, UniformColorFragment);
        using RenderPipeline pipeline = Pipeline(device, program, target, new VertexFormat(), TextureSamples.Samples1,
            new(EnableDepthTest: false, EnableDepthWrite: false));
        ReadOnlySpan<float> initial = [1, 0, 0, 1];
        using UniformBuffer uniform = new(device, 16, MemoryMarshal.AsBytes(initial));
        using UniformSet set = new(device, [new BoundUniform(0, uniform)], program, 0);

        long pass = OffscreenDraw.Begin(device, target, [OffscreenDraw.Black]);
        device.DrawListBindRenderPipeline(pass, pipeline);
        device.DrawListBindUniformSet(pass, set, 0);
        device.DrawListSetScissor(pass, 0, 0, Width / 2, Height);
        device.DrawListDraw(pass, proceduralVertexCount: 3);
        ReadOnlySpan<float> green = [1];
        uniform.UpdateData(sizeof(float), MemoryMarshal.AsBytes(green));
        device.DrawListSetScissor(pass, Width / 2, 0, Width / 2, Height);
        device.DrawListDraw(pass, proceduralVertexCount: 3);
        device.DrawListEnd();

        byte[] pixels = target.ReadColor();
        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                OffscreenDraw.Pixel(pixels, Width, x, y, (255, x < Width / 2 ? 0 : 255, 0, 255));
            }
        }
    }

    [TestMethod]
    [DynamicData(nameof(BackendCases.All), typeof(BackendCases))]
    public void ShaderBindings_BothStagesReadSparseBufferSlotWithDifferentBlockLayouts(string backend)
    {
        ShaderSource vertex = new("""
            cbuffer VertexValues : register(b2) { float red; };
            struct Output { float4 position : SV_Position; [[vk::location(2)]] float channel : TEXCOORD0; };
            Output Vertex(uint id : SV_VertexID)
            {
                float2 corner = float2((id << 1) & 2, id & 2);
                Output result = { float4(corner * 2.0 - 1.0, 0.5, 1.0), red };
                return result;
            }
            """, "Vertex");
        ShaderSource fragment = new("""
            cbuffer FragmentValues : register(b2) { float4 reserved; float4 tint; };
            float4 Pixel([[vk::location(2)]] float fromVertex : COLOR0) : SV_Target
            {
                return float4(fromVertex, tint.gba);
            }
            """, "Pixel");
        using BackendSession session = BackendSession.Start(backend, 64, 64);
        RenderingDevice device = session.Device;
        using Texture2D color = OffscreenDraw.Attachment(device, 1, 1);
        using Framebuffer target = new(device, [color]);
        using ShaderProgram program = TestShaders.Load(device, vertex, fragment);
        using RenderPipeline pipeline = Pipeline(device, program, target, new VertexFormat(), TextureSamples.Samples1,
            new(EnableDepthTest: false, EnableDepthWrite: false));
        ReadOnlySpan<float> values = [1, 0, 0, 0, 0, 1, 0, 1];
        using UniformBuffer shared = new(device, 32, MemoryMarshal.AsBytes(values));
        using UniformBuffer decoy = new(device, 32, new byte[32]);
        using UniformSet set = new(device, [new BoundUniform(0, decoy), new BoundUniform(1, decoy), new BoundUniform(2, shared)], program, 0);

        long pass = OffscreenDraw.Begin(device, target, [OffscreenDraw.Black]);
        device.DrawListBindRenderPipeline(pass, pipeline);
        device.DrawListBindUniformSet(pass, set, 0);
        device.DrawListDraw(pass, proceduralVertexCount: 3);
        device.DrawListEnd();

        OffscreenDraw.Pixel(target.ReadColor(), 1, 0, 0, (255, 255, 0, 255));
    }

    [TestMethod]
    [DynamicData(nameof(BackendCases.All), typeof(BackendCases))]
    public void ShaderBindings_RespectTextureRegistersAndStd140Offsets(string backend)
    {
        const string fragment = """
            cbuffer Parameters : register(b0)
            {
                float weight;
                float2 uv;
                int mode;
                float3 tint;
                float opacity;
                float4 gain;
            };

            float4 main() : SV_Target
            {
                float3 detail = noise.Sample(noiseSampler, uv).rgb;
                float3 scene = image.Sample(imageSampler, uv).rgb;
                return mode == 7 ? float4(lerp(scene, detail, weight) * tint, opacity) * gain : 0;
            }
            """;

        // std140 leaves gaps before float2 and float3 that native HLSL packing would use.
        Span<byte> data = stackalloc byte[64];
        data.Clear();
        MemoryMarshal.Write(data, 0.25f);
        MemoryMarshal.Write(data[8..], new Vector2(1.25f, 0.75f));
        MemoryMarshal.Write(data[16..], 7);
        MemoryMarshal.Write(data[32..], new Vector3(0.5f, 1, 0.25f));
        MemoryMarshal.Write(data[44..], 0.75f);
        MemoryMarshal.Write(data[48..], new Vector4(1, 0.5f, 1, 0.5f));

        // Clamp selects magenta from t0, repeat selects cyan from t1.
        byte[] pixels = DrawWithTexturePairs(backend, fragment, data);
        OffscreenDraw.Pixel(pixels, 1, 0, 0, (96, 32, 64, 96), tolerance: 1);
    }

    [TestMethod]
    [DynamicData(nameof(BackendCases.All), typeof(BackendCases))]
    public void ShaderBindings_UnusedFirstTextureDoesNotRenumberSecondPair(string backend)
    {
        const string fragment = """
            cbuffer Parameters : register(b0) { float2 uv; };
            float4 main() : SV_Target { return noise.Sample(noiseSampler, uv); }
            """;
        ReadOnlySpan<float> data = [1.25f, 0.75f, 0, 0];
        byte[] pixels = DrawWithTexturePairs(backend, fragment, MemoryMarshal.AsBytes(data));
        OffscreenDraw.Pixel(pixels, 1, 0, 0, (0, 255, 255, 255));
    }

    [TestMethod]
    [DynamicData(nameof(BackendCases.All), typeof(BackendCases))]
    public void ShaderBindings_OneTextureCanUseTwoDifferentSamplerRegisters(string backend)
    {
        const string fragment = """
            cbuffer Parameters : register(b0) { float2 uv; };
            float4 main() : SV_Target
            {
                return float4(image.Sample(noiseSampler, uv).rg, image.Sample(imageSampler, uv).ba);
            }
            """;
        ReadOnlySpan<float> data = [1.25f, 0.75f, 0, 0];
        byte[] pixels = DrawWithTexturePairs(backend, fragment, MemoryMarshal.AsBytes(data));
        OffscreenDraw.Pixel(pixels, 1, 0, 0, (255, 255, 255, 255));
    }

    private static byte[] DrawWithTexturePairs(string backend, string fragment, ReadOnlySpan<byte> data)
    {
        const string textures = """
            Texture2D noise : register(t1);
            SamplerState noiseSampler : register(s1);
            Texture2D image : register(t0);
            SamplerState imageSampler : register(s0);

            """;
        using BackendSession session = BackendSession.Start(backend, 64, 64);
        RenderingDevice device = session.Device;
        using Texture2D color = OffscreenDraw.Attachment(device, 1, 1);
        using Framebuffer target = new(device, [color]);
        using ShaderProgram program = TestShaders.Load(device, ProceduralVertex, new ShaderSource(textures + fragment));
        using RenderPipeline pipeline = Pipeline(device, program, target, new VertexFormat(), TextureSamples.Samples1,
            new(EnableDepthTest: false, EnableDepthWrite: false));
        using Texture2D image = new(device, 2, 2, DataFormat.R8G8B8A8Unorm,
            [0, 0, 0, 0, 0, 0, 0, 0,
             255, 255, 0, 255, 255, 0, 255, 255]);
        using Texture2D noise = new(device, 2, 2, DataFormat.R8G8B8A8Unorm,
            [0, 0, 0, 0, 0, 0, 0, 0,
             0, 255, 255, 255, 0, 0, 0, 0]);
        using Sampler clamp = new(device, SamplerState.NearestClamp);
        using Sampler repeat = new(device, SamplerState.NearestRepeat);
        using UniformBuffer parameters = new(device, (uint)data.Length, data);
        using UniformSet set = new(device, [new BoundUniform(0, parameters), new BoundUniform(0, image, clamp),
            new BoundUniform(1, noise, repeat)], program, 0);

        long pass = OffscreenDraw.Begin(device, target, [OffscreenDraw.Black]);
        device.DrawListBindRenderPipeline(pass, pipeline);
        device.DrawListBindUniformSet(pass, set, 0);
        device.DrawListDraw(pass, proceduralVertexCount: 3);
        device.DrawListEnd();
        return target.ReadColor();
    }

    private static readonly ShaderSource UniformColorFragment = new(

        """
        cbuffer ColorBlock : register(b0) { float4 value; };
        float4 main() : SV_Target { return value; }
        """);

    private static RenderPipeline Pipeline(RenderingDevice device, ShaderProgram program, Framebuffer target, VertexFormat vertexFormat,
        TextureSamples samples, PipelineDepthStencilState depthStencil)
        => new RenderPipeline(device, program, target.Format, vertexFormat, RenderPrimitive.Triangles,
            new PipelineRasterizationState(CullMode: PolygonCullMode.Disabled), new PipelineMultisampleState(samples),
            depthStencil, new PipelineColorBlendState());

    private static PipelineDepthStencilState Stencil(StencilFaceState face)
        => new(EnableDepthTest: false, EnableDepthWrite: false, EnableStencilTest: true, FrontStencil: face, BackStencil: face);

    private static byte[] Read(RenderingDevice device, Framebuffer target, TextureSamples samples)
    {
        if (samples == TextureSamples.Samples1)
        {
            return target.ReadColor();
        }

        using Texture2D color = OffscreenDraw.Attachment(device, Width, Height);
        using Framebuffer resolved = new(device, [color]);
        target.ResolveColorTo(resolved);
        return resolved.ReadColor();
    }

    private static void AssertRegion(byte[] pixels, Func<int, int, bool> covered, (int, int, int, int) color)
    {
        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                OffscreenDraw.Pixel(pixels, Width, x, y, covered(x, y) ? color : (0, 0, 0, 255));
            }
        }
    }

    private static readonly ShaderSource PositionedVertex = new(

        "float4 main(float3 position : POSITION0) : SV_Position { return float4(position, 1); }");

    private static readonly ShaderSource ProceduralVertex = new(

        """
        float4 main(uint id : SV_VertexID) : SV_Position
        {
            float2 corner = float2((id << 1) & 2, id & 2);
            return float4(corner * 2.0 - 1.0, 0.5, 1.0);
        }
        """);

    private static readonly ShaderSource RedFragment = new(

        "float4 main() : SV_Target { return float4(1, 0, 0, 1); }");

    private static readonly ShaderSource GreenFragment = new(

        "float4 main() : SV_Target { return float4(0, 1, 0, 1); }");
}
