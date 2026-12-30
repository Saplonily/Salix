namespace Salix;

/// <summary>Blend state of a single color attachment.</summary>
public readonly record struct PipelineColorBlendAttachment(
    bool EnableBlend = false,
    BlendFactor SourceColorBlendFactor = BlendFactor.SourceAlpha,
    BlendFactor DestinationColorBlendFactor = BlendFactor.OneMinusSourceAlpha,
    BlendOperation ColorBlendOperation = BlendOperation.Add,
    BlendFactor SourceAlphaBlendFactor = BlendFactor.One,
    BlendFactor DestinationAlphaBlendFactor = BlendFactor.OneMinusSourceAlpha,
    BlendOperation AlphaBlendOperation = BlendOperation.Add
);

