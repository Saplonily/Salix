namespace Salix.Rendering;

/// <summary>Immutable shader, sampling and blending state for Canvas drawing. The shader is borrowed.</summary>
public sealed record CanvasMaterial
{
    private readonly SamplerState[] _extraSamplers;

    public CanvasMaterial(SamplerState sampler, PipelineColorBlendAttachment blend)
        : this(sampler, blend, null, []) { }

    private CanvasMaterial(SamplerState sampler, PipelineColorBlendAttachment blend, CanvasShader? shader, SamplerState[] extraSamplers)
    {
        Sampler = sampler;
        Blend = blend;
        Shader = shader;
        _extraSamplers = extraSamplers;
    }

    public SamplerState Sampler { get; }
    public PipelineColorBlendAttachment Blend { get; }
    public CanvasShader? Shader { get; }
    internal ReadOnlySpan<SamplerState> ExtraSamplers => _extraSamplers;

    public CanvasMaterial WithShader(CanvasShader shader)
    {
        ArgumentNullException.ThrowIfNull(shader);
        ObjectDisposedException.ThrowIf(shader.IsDisposed, shader);
        if (Shader == shader) return this;
        var samplers = new SamplerState[shader.Layout.Textures.Length];
        Array.Fill(samplers, SamplerState.NearestClamp);
        return new(Sampler, Blend, shader, samplers);
    }

    public CanvasMaterial WithSampler(SamplerState sampler) => new(sampler, Blend, Shader, _extraSamplers);

    public CanvasMaterial WithSampler(string name, SamplerState sampler)
    {
        ArgumentNullException.ThrowIfNull(name);
        CanvasShader shader = Shader ?? throw new InvalidOperationException(SR.MaterialShaderRequired);
        ObjectDisposedException.ThrowIf(shader.IsDisposed, shader);
        int index = shader.Layout.Textures.IndexOf(name);
        if (index < 0)
        {
            throw new ArgumentException(SR.TextureParameterUnknown(name), nameof(name));
        }
        SamplerState[] samplers = (SamplerState[])_extraSamplers.Clone();
        samplers[index] = sampler;
        return new(Sampler, Blend, shader, samplers);
    }

    public CanvasMaterial WithBlend(PipelineColorBlendAttachment blend) => new(Sampler, blend, Shader, _extraSamplers);

    public bool Equals(CanvasMaterial? other) => ReferenceEquals(this, other) ||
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

    public static CanvasMaterial Default { get; } = new(
        SamplerState.NearestClamp,
        new PipelineColorBlendAttachment(EnableBlend: true, SourceColorBlendFactor: BlendFactor.One));
}
