using System.Runtime.InteropServices;

namespace Salix.Tests.Graphics;

public sealed partial class TextureSamplingTests
{
    internal sealed class TextureQuad : VisualScene
    {
        private readonly VertexArray _array;
        private readonly UniformSet _set;
        private readonly RenderPipeline _pipeline;

        public TextureQuad(RenderingDevice device, Texture texture, FramebufferFormat? framebufferFormat = null,
            TextureSamples samples = TextureSamples.Samples1, PipelineDepthStencilState? depthStencil = null, ShaderSource? fragmentSource = null,
            SamplerState? samplerState = null)
        {
            float[] vertices = [-1, 1, 0, 0, 1, 1, 1, 0, -1, -1, 0, 1, 1, -1, 1, 1];
            VertexBuffer buffer = Track(new VertexBuffer(device, (uint)(vertices.Length * sizeof(float)), MemoryMarshal.AsBytes(vertices.AsSpan())));
            VertexFormat vertexFormat = new(
                new VertexAttribute(0, "POSITION", 0, DataFormat.R32G32Float, 0, 16),
                new VertexAttribute(1, "TEXCOORD", 0, DataFormat.R32G32Float, 8, 16));
            _array = Track(new VertexArray(device, 4, vertexFormat, [buffer]));
            Sampler sampler = Track(new Sampler(device, samplerState ?? SamplerState.NearestClamp));
            ShaderProgram program = Program(device, QuadrantScene.TexturedQuadVertexShader, fragmentSource ?? QuadrantScene.TexturedPixelShader);
            _set = Track(new UniformSet(device,
                [new BoundUniform(0, texture, sampler)], program, 0));
            _pipeline = Track(new RenderPipeline(device, program, framebufferFormat ?? device.ScreenFormat,
                vertexFormat, RenderPrimitive.TriangleStrip, NoCulling, new PipelineMultisampleState(samples), depthStencil ?? NoDepth,
                new PipelineColorBlendState()));
        }

        public override string Name => "texture-sampling";

        public override void Draw(RenderingDevice device, int width, int height)
        {
            long pass = device.DrawListBeginForScreen(clearColor: new ClearColor(0, 0, 0, 1));
            DrawQuad(device, pass, width, height);
            device.DrawListEnd();
        }

        public void DrawQuad(RenderingDevice device, long pass, int width, int height)
        {
            device.DrawListSetViewport(pass, 0, 0, width, height);
            device.DrawListBindRenderPipeline(pass, _pipeline);
            device.DrawListBindVertexArray(pass, _array);
            device.DrawListBindUniformSet(pass, _set, 0);
            device.DrawListDraw(pass);
        }
    }
}
