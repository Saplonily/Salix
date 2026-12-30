namespace Salix;

/// <summary>Color blend state of a render pipeline, one entry per attachment.</summary>
public sealed class PipelineColorBlendState
{
    public PipelineColorBlendAttachment[] Attachments { get; init; } = [new PipelineColorBlendAttachment()];
}

