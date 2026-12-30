namespace Salix.Rendering;

/// <summary>Immutable shader, sampling and blending state for 2D drawing. The shader is borrowed.</summary>
public sealed record Material2D
{
    private readonly SamplerState[] _extraSamplers;

    public Material2D(SamplerState sampler, PipelineColorBlendAttachment blend)
        : this(sampler, blend, null, []) { }

    private Material2D(SamplerState sampler, PipelineColorBlendAttachment blend, Shader2D? shader, SamplerState[] extraSamplers)
    {
        Sampler = sampler;
        Blend = blend;
        Shader = shader;
        _extraSamplers = extraSamplers;
    }

    public SamplerState Sampler { get; }
    public PipelineColorBlendAttachment Blend { get; }
    public Shader2D? Shader { get; }
    internal ReadOnlySpan<SamplerState> ExtraSamplers => _extraSamplers;

    public Material2D WithShader(Shader2D shader)
    {
        ArgumentNullException.ThrowIfNull(shader);
        ObjectDisposedException.ThrowIf(shader.IsDisposed, shader);
        if (Shader == shader) return this;
        var samplers = new SamplerState[shader.Textures.Length];
        Array.Fill(samplers, SamplerState.NearestClamp);
        return new(Sampler, Blend, shader, samplers);
    }

    public Material2D WithSampler(SamplerState sampler) => new(sampler, Blend, Shader, _extraSamplers);

    public Material2D WithSampler(string name, SamplerState sampler)
    {
        ArgumentNullException.ThrowIfNull(name);
        Shader2D shader = RequireShader();
        int index = Array.IndexOf(shader.Textures, name);
        if (index < 0)
        {
            throw new ArgumentException(SR.TextureParameterUnknown(name), nameof(name));
        }
        SamplerState[] samplers = (SamplerState[])_extraSamplers.Clone();
        samplers[index] = sampler;
        return new(Sampler, Blend, shader, samplers);
    }

    public Material2D WithBlend(PipelineColorBlendAttachment blend) => new(Sampler, blend, Shader, _extraSamplers);

    public MaterialParameters CreateParameters() => new(RequireShader());

    private Shader2D RequireShader()
    {
        Shader2D shader = Shader ?? throw new InvalidOperationException(SR.MaterialShaderRequired);
        ObjectDisposedException.ThrowIf(shader.IsDisposed, shader);
        return shader;
    }

    public bool Equals(Material2D? other) => ReferenceEquals(this, other) ||
        other is not null && Shader == other.Shader && Sampler == other.Sampler && Blend == other.Blend &&
        ExtraSamplers.SequenceEqual(other.ExtraSamplers);

    public override int GetHashCode()
    {
        HashCode hash = new();
        hash.Add(Shader);
        hash.Add(Sampler);
        hash.Add(Blend);
        foreach (SamplerState sampler in _extraSamplers) hash.Add(sampler);
        return hash.ToHashCode();
    }

    public static Material2D Default { get; } = new(
        SamplerState.NearestClamp,
        new PipelineColorBlendAttachment(EnableBlend: true, SourceColorBlendFactor: BlendFactor.One));
}
