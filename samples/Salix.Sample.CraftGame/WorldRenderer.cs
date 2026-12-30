using System.Numerics;
using System.Runtime.InteropServices;
using Salix.Resource;

namespace Salix.Sample.CraftGame;

internal sealed class WorldRenderer : IDisposable
{
    private readonly RenderingDevice _device;
    private readonly ShaderProgram _program;
    private readonly RenderPipeline _pipeline;
    private readonly Sampler _sampler;
    private readonly UniformBuffer _camera;
    private readonly UniformSet _bindings;
    private readonly VertexFormat _vertexFormat;
    private VertexBuffer? _buffer;
    private VertexArray? _vertices;

    private readonly record struct Vertex(Vector3 Position, Vector2 Uv, float Light);
    private readonly record struct Face(int X, int Y, int Z, Vector3 Origin, Vector3 Right, Vector3 Down, float Light);

    private static readonly Face[] Faces =
    [
        new(0, 1, 0, new(0, 1, 1), Vector3.UnitX, -Vector3.UnitZ, 1f),
        new(0, -1, 0, new(0, 0, 0), Vector3.UnitX, Vector3.UnitZ, 0.43f),
        new(1, 0, 0, new(1, 1, 1), -Vector3.UnitZ, -Vector3.UnitY, 0.75f),
        new(-1, 0, 0, new(0, 1, 0), Vector3.UnitZ, -Vector3.UnitY, 0.83f),
        new(0, 0, 1, new(0, 1, 1), Vector3.UnitX, -Vector3.UnitY, 0.71f),
        new(0, 0, -1, new(1, 1, 0), -Vector3.UnitX, -Vector3.UnitY, 0.9f),
    ];

    public WorldRenderer(RenderingDevice device, Texture2D tiles)
    {
        _device = device;
        _program = new ShaderProgramLoader(device).Load("world", Shaders.ShaderStages());
        try
        {
            _vertexFormat = new VertexFormat(
                new VertexAttribute(0, "POSITION", 0, DataFormat.R32G32B32Float, 0, 24),
                new VertexAttribute(1, "TEXCOORD", 0, DataFormat.R32G32Float, 12, 24),
                new VertexAttribute(2, "TEXCOORD", 1, DataFormat.R32Float, 20, 24));
            _pipeline = new RenderPipeline(device, _program, device.ScreenFormat, _vertexFormat,
                RenderPrimitive.Triangles, new PipelineRasterizationState(CullMode: PolygonCullMode.Disabled),
                new PipelineMultisampleState(), new PipelineDepthStencilState(EnableDepthTest: true, EnableDepthWrite: true),
                new PipelineColorBlendState());
            _sampler = new Sampler(device, SamplerState.NearestClamp);
            _camera = new UniformBuffer(device, 64);
            _bindings = new UniformSet(device, [
                new BoundUniform(0, _camera),
                new BoundUniform(0, tiles, _sampler),
            ], _program, 0);
        }
        catch
        {
            _camera?.Dispose();
            _sampler?.Dispose();
            _pipeline?.Dispose();
            _program.Dispose();
            throw;
        }
    }

    public void Rebuild(VoxelWorld world)
    {
        List<Vertex> mesh = [];
        for (int y = 0; y < VoxelWorld.SizeY; y++)
            for (int z = 0; z < VoxelWorld.SizeZ; z++)
                for (int x = 0; x < VoxelWorld.SizeX; x++)
                {
                    BlockType block = world.GetBlock(x, y, z);
                    if (block == BlockType.Air)
                    {
                        continue;
                    }

                    foreach (Face face in Faces)
                    {
                        if (world.IsSolid(x + face.X, y + face.Y, z + face.Z))
                        {
                            continue;
                        }

                        int tile = block switch
                        {
                            BlockType.Grass when face.Y > 0 => BlockTiles.GrassTop,
                            BlockType.Grass when face.Y == 0 => BlockTiles.GrassSide,
                            BlockType.Stone => BlockTiles.Stone,
                            _ => BlockTiles.Dirt,
                        };
                        AddFace(mesh, new Vector3(x, y, z), face, tile);
                    }
                }

        Upload(mesh);
    }

    public void Draw(long drawList, Matrix4x4 transform)
    {
        if (_vertices is null)
        {
            return;
        }

        // System.Numerics stores row-vector matrices; both shaders read these bytes as column-major.
        _camera.UpdateData(0, MemoryMarshal.AsBytes(MemoryMarshal.CreateReadOnlySpan(ref transform, 1)));
        _device.DrawListBindRenderPipeline(drawList, _pipeline);
        _device.DrawListBindVertexArray(drawList, _vertices);
        _device.DrawListBindUniformSet(drawList, _bindings, 0);
        _device.DrawListDraw(drawList);
    }

    public void Dispose()
    {
        _vertices?.Dispose();
        _buffer?.Dispose();
        _bindings.Dispose();
        _camera.Dispose();
        _sampler.Dispose();
        _pipeline.Dispose();
        _program.Dispose();
    }

    private void Upload(List<Vertex> mesh)
    {
        _vertices?.Dispose();
        _vertices = null;
        _buffer?.Dispose();
        _buffer = null;
        if (mesh.Count == 0)
        {
            return;
        }

        ReadOnlySpan<byte> bytes = MemoryMarshal.AsBytes(CollectionsMarshal.AsSpan(mesh));
        _buffer = new VertexBuffer(_device, (uint)bytes.Length, bytes);
        _vertices = new VertexArray(_device, (uint)mesh.Count, _vertexFormat, [_buffer]);
    }

    private static void AddFace(List<Vertex> mesh, Vector3 block, Face face, int tile)
    {
        float top = (tile * BlockTiles.Size + 0.5f) / (BlockTiles.Size * BlockTiles.Count);
        float bottom = ((tile + 1) * BlockTiles.Size - 0.5f) / (BlockTiles.Size * BlockTiles.Count);
        Vector3 origin = block + face.Origin;
        Vertex a = new(origin, new(0, top), face.Light);
        Vertex b = new(origin + face.Right, new(1, top), face.Light);
        Vertex c = new(origin + face.Right + face.Down, new(1, bottom), face.Light);
        Vertex d = new(origin + face.Down, new(0, bottom), face.Light);
        mesh.Add(a);
        mesh.Add(b);
        mesh.Add(c);
        mesh.Add(a);
        mesh.Add(c);
        mesh.Add(d);
    }

    private static readonly EmbeddedResourceBlobSource Shaders = new(typeof(WorldRenderer).Assembly, "Content/");
}
