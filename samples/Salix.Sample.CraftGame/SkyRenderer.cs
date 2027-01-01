using System.Numerics;
using System.Runtime.InteropServices;
using Salix.IO;
using Salix.Resource;

namespace Salix.Sample.CraftGame;

internal sealed class SkyRenderer : IDisposable
{
    private readonly RenderingDevice _device;
    private readonly TextureCube _cube;
    private readonly ShaderProgram _program;
    private readonly RenderPipeline _pipeline;
    private readonly Sampler _sampler;
    private readonly UniformBuffer _camera;
    private readonly UniformSet _bindings;

    public SkyRenderer(RenderingDevice device)
    {
        _device = device;
        _program = new ShaderProgramLoader(device).Load("sky.shader", Shaders);
        try
        {
            int size = SkyTexture.FaceSize;
            _cube = new TextureCube(device, new TextureFormat(DataFormat.R8G8B8A8Srgb, size, size,
                Type: TextureType.TextureCube, Usage: TextureUsageBits.Sampling), SkyTexture.Generate());
            _pipeline = new RenderPipeline(device, _program, device.ScreenFormat, new VertexFormat(),
                RenderPrimitive.Triangles, new PipelineRasterizationState(CullMode: PolygonCullMode.Disabled),
                new PipelineMultisampleState(), new PipelineDepthStencilState(EnableDepthTest: false, EnableDepthWrite: false),
                new PipelineColorBlendState());
            _sampler = new Sampler(device, SamplerState.LinearClamp);
            _camera = new UniformBuffer(device, 64);
            _bindings = new UniformSet(device, [
                new BoundUniform(0, _camera),
                new BoundUniform(0, _cube, _sampler),
            ], _program, 0);
        }
        catch
        {
            _camera?.Dispose();
            _sampler?.Dispose();
            _pipeline?.Dispose();
            _cube?.Dispose();
            _program.Dispose();
            throw;
        }
    }

    public void Draw(long drawList, Matrix4x4 view, Matrix4x4 projection)
    {
        // Unproject into world directions using camera rotation only, so walking cannot move the sky.
        view.Translation = Vector3.Zero;
        Matrix4x4.Invert(view * projection, out Matrix4x4 clipToDirection);
        _camera.UpdateData(0, MemoryMarshal.AsBytes(MemoryMarshal.CreateReadOnlySpan(ref clipToDirection, 1)));
        _device.DrawListBindRenderPipeline(drawList, _pipeline);
        _device.DrawListBindUniformSet(drawList, _bindings, 0);
        _device.DrawListDraw(drawList, proceduralVertexCount: 3);
    }

    public void Dispose()
    {
        _bindings.Dispose();
        _camera.Dispose();
        _sampler.Dispose();
        _pipeline.Dispose();
        _cube.Dispose();
        _program.Dispose();
    }

    private static readonly EmbeddedResourceBlobSource Shaders = new(typeof(SkyRenderer).Assembly, "Content/");
}
