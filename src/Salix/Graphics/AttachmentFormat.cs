namespace Salix;

/// <summary>Format description of a framebuffer attachment.</summary>
public readonly record struct AttachmentFormat(
    DataFormat Format,
    TextureSamples Samples = TextureSamples.Samples1,
    uint UsageFlags = 0
);

