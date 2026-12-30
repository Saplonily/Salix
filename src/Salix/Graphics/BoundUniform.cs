namespace Salix;

/// <summary>A typed resource binding. Its resources are borrowed by the uniform set.</summary>
public readonly struct BoundUniform
{
    private readonly GraphicsResource _resource;
    private readonly Sampler? _sampler;

    public BoundUniform(uint binding, UniformBuffer buffer) : this(binding, UniformType.UniformBuffer, buffer) { }
    public BoundUniform(uint binding, Texture texture) : this(binding, UniformType.Texture, texture) { }
    public BoundUniform(uint binding, Sampler sampler) : this(binding, UniformType.Sampler, sampler) { }

    public BoundUniform(uint binding, Texture texture, Sampler sampler) : this(binding, UniformType.SamplerWithTexture, texture)
    {
        ArgumentNullException.ThrowIfNull(sampler);
        _sampler = sampler;
    }

    private BoundUniform(uint binding, UniformType type, GraphicsResource resource)
    {
        ArgumentNullException.ThrowIfNull(resource);
        Binding = binding;
        Type = type;
        _resource = resource;
    }

    public uint Binding { get; }
    public UniformType Type { get; }

    internal BackendUniform Resolve(RenderingDevice device)
        => new(Type, Binding, device.HandleOf(_resource), _sampler is null ? default : device.HandleOf(_sampler));
}

