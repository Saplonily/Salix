using System.Drawing;
using System.Runtime.InteropServices;
using Salix.Resource;

namespace Salix.Rendering;

/// <summary>Executes ordered 2D drawing operations on a rendering device.</summary>
public sealed class Renderer2D : IDisposable
{
    private const int QuadCapacity = 2048;
    private readonly CanvasShader _spriteShader;
    private readonly IndexBuffer _indexBuffer;
    private readonly IndexArray _indexArray;
    private readonly VertexBuffer _vertexBuffer;
    private readonly VertexArray _vertexArray;
    private readonly VertexPositionTextureColor[] _vertices = new VertexPositionTextureColor[QuadCapacity * QuadGeometry.VertexCount];
    private readonly Dictionary<(ShaderProgram Program, FramebufferFormat Format, PipelineColorBlendAttachment Blend), RenderPipeline> _pipelines = [];
    private readonly Dictionary<SamplerState, Sampler> _samplers = [];
    private readonly Dictionary<CanvasShader, UniformBuffer> _buffers = [];
    private readonly Dictionary<UniformKey, UniformSet> _uniformSets = [];
    private Texture2D? _whiteTexture;
    private Texture2D? _texture;
    private CanvasMaterial _material = CanvasMaterial.Default;
    private MaterialSnapshot _snapshot;
    private Rectangle _clip;
    private int _quadCount;
    private RenderFrame? _activeFrame;
    private bool _disposed;

    public Renderer2D(RenderingDevice device)
    {
        ArgumentNullException.ThrowIfNull(device);
        Device = device;
        EmbeddedResourceBlobSource builtIns = new(typeof(Renderer2D).Assembly, "Content/");
        _spriteShader = new CanvasShaderLoader(device).Load("sprite.canvasshader", builtIns);
        try
        {
            _vertexBuffer = new VertexBuffer(device, (uint)(_vertices.Length * VertexPositionTextureColor.Stride), isDynamic: true);
            _vertexArray = new VertexArray(device, (uint)_vertices.Length, VertexPositionTextureColor.Format, [_vertexBuffer]);
            ReadOnlySpan<ushort> indices = QuadGeometry.CreateIndices(QuadCapacity);
            _indexBuffer = new IndexBuffer(device, (uint)indices.Length * sizeof(ushort), IndexBufferFormat.UInt16,
                MemoryMarshal.AsBytes(indices));
            _indexArray = new IndexArray(device, _indexBuffer, 0, (uint)indices.Length);
        }
        catch
        {
            _indexBuffer?.Dispose();
            _vertexArray?.Dispose();
            _vertexBuffer?.Dispose();
            _spriteShader.Dispose();
            throw;
        }
    }

    internal RenderingDevice Device { get; }
    internal MaterialSnapshots Snapshots { get; } = new();
    internal Texture2D WhiteTexture => _whiteTexture ??= new Texture2D(Device, 1, 1, DataFormat.R8G8B8A8Unorm, [255, 255, 255, 255]);

    public RenderFrame BeginFrame(int width, int height)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_activeFrame is not null)
        {
            throw new InvalidOperationException(SR.FrameAlreadyActive);
        }
        if (width <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(width), SR.FrameSizeInvalid);
        }
        if (height <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(height), SR.FrameSizeInvalid);
        }

        PurgeDisposedResources();
        return _activeFrame = new RenderFrame(this, width, height);
    }

    internal void EndFrame(RenderFrame frame)
    {
        if (!ReferenceEquals(_activeFrame, frame))
        {
            throw new InvalidOperationException(SR.FrameDoesNotBelongToRenderer);
        }
        _activeFrame = null;
    }

    internal Span<VertexPositionTextureColor> ReserveQuad(RenderPass pass, Texture2D texture, CanvasMaterial material,
        MaterialSnapshot snapshot, Rectangle clip)
    {
        if (_quadCount == QuadCapacity || _texture != texture || _material != material || _snapshot != snapshot || _clip != clip)
        {
            Flush(pass);
            _texture = texture;
            _material = material;
            _snapshot = snapshot;
            _clip = clip;
        }

        int start = _quadCount++ * QuadGeometry.VertexCount;
        return _vertices.AsSpan(start, QuadGeometry.VertexCount);
    }

    internal void Flush(RenderPass pass)
    {
        if (_texture is null)
        {
            return;
        }

        // Detach the batch before submission so a failing draw cannot be replayed by Dispose.
        Texture2D texture = _texture;
        int count = _quadCount;
        _texture = null;
        _quadCount = 0;
        CanvasMaterial material = _material;
        _material = CanvasMaterial.Default;
        ObjectDisposedException.ThrowIf(texture.IsDisposed, texture);
        CanvasShader shader = material.Shader ?? _spriteShader;
        ShaderProgram program = shader.Program;
        ObjectDisposedException.ThrowIf(program.IsDisposed, program);
        ReadOnlyMemory<Texture2D> extras = Snapshots.Textures(_snapshot, material.ExtraSamplers.Length);
        foreach (Texture2D extra in extras.Span) ObjectDisposedException.ThrowIf(extra.IsDisposed, extra);

        ReadOnlySpan<VertexPositionTextureColor> vertices = _vertices.AsSpan(0, count * QuadGeometry.VertexCount);
        _vertexBuffer.UpdateData(0, MemoryMarshal.AsBytes(vertices));
        long list = pass.DrawList;
        Device.DrawListSetScissor(list, _clip.X, _clip.Y, _clip.Width, _clip.Height);
        Device.DrawListBindRenderPipeline(list, GetPipeline(program, pass.Target.Format, material.Blend));
        Device.DrawListBindVertexArray(list, _vertexArray);
        Device.DrawListBindIndexArray(list, _indexArray);
        UniformBuffer? buffer = UploadParameters(shader, _snapshot);
        Device.DrawListBindUniformSet(list, GetUniformSet(new UniformKey(texture, material, extras), program, buffer), 0);
        Device.DrawListDrawIndexed(list, (uint)(count * QuadGeometry.IndexCount));
    }

    private RenderPipeline GetPipeline(ShaderProgram program, FramebufferFormat format, PipelineColorBlendAttachment blend)
    {
        if (!_pipelines.TryGetValue((program, format, blend), out RenderPipeline? pipeline))
        {
            pipeline = new RenderPipeline(Device, program, format, VertexPositionTextureColor.Format, RenderPrimitive.Triangles,
                new PipelineRasterizationState(CullMode: PolygonCullMode.Disabled), new PipelineMultisampleState(),
                new PipelineDepthStencilState(EnableDepthTest: false, EnableDepthWrite: false),
                new PipelineColorBlendState { Attachments = [blend] });
            _pipelines.Add((program, format, blend), pipeline);
        }
        return pipeline;
    }

    private Sampler GetSampler(SamplerState state)
    {
        if (!_samplers.TryGetValue(state, out Sampler? sampler))
        {
            sampler = new Sampler(Device, state);
            _samplers.Add(state, sampler);
        }
        return sampler;
    }

    private UniformBuffer? UploadParameters(CanvasShader shader, MaterialSnapshot snapshot)
    {
        int size = shader.Layout.BlockSize;
        if (size == 0) return null;
        ReadOnlySpan<byte> data = Snapshots.Data(snapshot, size);
        if (!_buffers.TryGetValue(shader, out UniformBuffer? buffer))
        {
            buffer = new UniformBuffer(Device, (uint)data.Length, data);
            _buffers.Add(shader, buffer);
        }
        else
        {
            buffer.UpdateData(0, data);
        }
        return buffer;
    }

    private UniformSet GetUniformSet(UniformKey key, ShaderProgram program, UniformBuffer? buffer)
    {
        if (_uniformSets.TryGetValue(key, out UniformSet? set)) return set;

        var bindings = new BoundUniform[1 + key.Extras.Length + (buffer is null ? 0 : 1)];
        bindings[0] = new BoundUniform(0, key.Texture, GetSampler(key.Material.Sampler));
        for (int i = 0; i < key.Extras.Length; i++)
        {
            bindings[i + 1] = new BoundUniform((uint)i + 1, key.Extras.Span[i], GetSampler(key.Material.ExtraSamplers[i]));
        }
        if (buffer is not null) bindings[^1] = new BoundUniform(0, buffer);
        // A cached key must not borrow the pass's reusable snapshot storage.
        key = key with { Extras = key.Extras.ToArray() };
        set = new UniformSet(Device, bindings, program, 0);
        _uniformSets.Add(key, set);
        return set;
    }

    private readonly record struct UniformKey(Texture2D Texture, CanvasMaterial Material, ReadOnlyMemory<Texture2D> Extras)
    {
        public bool Equals(UniformKey other) => Texture == other.Texture && Material.Shader == other.Material.Shader &&
            Material.Sampler == other.Material.Sampler && Material.ExtraSamplers.SequenceEqual(other.Material.ExtraSamplers) &&
            Extras.Span.SequenceEqual(other.Extras.Span);

        public override int GetHashCode()
        {
            HashCode hash = new();
            hash.Add(Texture);
            hash.Add(Material.Shader);
            hash.Add(Material.Sampler);
            foreach (SamplerState sampler in Material.ExtraSamplers) hash.Add(sampler);
            foreach (Texture2D texture in Extras.Span) hash.Add(texture);
            return hash.ToHashCode();
        }

        internal bool IsExpired()
        {
            if (Texture.IsDisposed || Material.Shader?.IsDisposed == true) return true;
            foreach (Texture2D texture in Extras.Span)
            {
                if (texture.IsDisposed) return true;
            }
            return false;
        }
    }

    private void PurgeDisposedResources()
    {
        foreach (var entry in _uniformSets)
        {
            if (entry.Key.IsExpired())
            {
                _uniformSets.Remove(entry.Key);
                entry.Value.Dispose();
            }
        }
        foreach (var entry in _buffers)
        {
            if (entry.Key.IsDisposed)
            {
                _buffers.Remove(entry.Key);
                entry.Value.Dispose();
            }
        }
        foreach (var entry in _pipelines)
        {
            if (entry.Key.Program.IsDisposed)
            {
                _pipelines.Remove(entry.Key);
                entry.Value.Dispose();
            }
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }
        if (_activeFrame is not null)
        {
            throw new InvalidOperationException(SR.EndFrameBeforeDisposingRenderer);
        }

        _disposed = true;
        foreach (UniformSet set in _uniformSets.Values) set.Dispose();
        foreach (UniformBuffer buffer in _buffers.Values) buffer.Dispose();
        foreach (Sampler sampler in _samplers.Values) sampler.Dispose();
        foreach (RenderPipeline pipeline in _pipelines.Values) pipeline.Dispose();
        _uniformSets.Clear();
        _buffers.Clear();
        _samplers.Clear();
        _pipelines.Clear();
        _whiteTexture?.Dispose();
        _indexArray.Dispose();
        _indexBuffer.Dispose();
        _vertexArray.Dispose();
        _vertexBuffer.Dispose();
        _spriteShader.Dispose();
    }
}
