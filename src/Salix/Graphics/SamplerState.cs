namespace Salix;

/// <summary>Sampler state.</summary>
public readonly record struct SamplerState(
    SamplerFilter MagnificationFilter = SamplerFilter.Linear,
    SamplerFilter MinificationFilter = SamplerFilter.Linear,
    SamplerFilter MipmapFilter = SamplerFilter.Linear,
    SamplerRepeatMode RepeatU = SamplerRepeatMode.ClampToEdge,
    SamplerRepeatMode RepeatV = SamplerRepeatMode.ClampToEdge,
    SamplerRepeatMode RepeatW = SamplerRepeatMode.ClampToEdge,
    float AnisotropyMaximum = 1.0f
)
{
    public static SamplerState NearestClamp => new(SamplerFilter.Nearest, SamplerFilter.Nearest, SamplerFilter.Nearest);
    public static SamplerState LinearClamp => new(SamplerFilter.Linear);
    public static SamplerState NearestRepeat => new(SamplerFilter.Nearest, SamplerFilter.Nearest, SamplerFilter.Nearest,
        SamplerRepeatMode.Repeat, SamplerRepeatMode.Repeat, SamplerRepeatMode.Repeat);
    public static SamplerState LinearRepeat => new(RepeatU: SamplerRepeatMode.Repeat, RepeatV: SamplerRepeatMode.Repeat,
        RepeatW: SamplerRepeatMode.Repeat);
}

