namespace Salix;

/// <summary>Multisample state.</summary>
public readonly record struct PipelineMultisampleState(
    TextureSamples SampleCount = TextureSamples.Samples1
)
{
    public PipelineMultisampleState() : this(TextureSamples.Samples1)
    {
    }
}

