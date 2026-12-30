namespace Salix;

/// <summary>A uniform binding resolved to device-local handles for the backend.</summary>
public readonly record struct BackendUniform
{
    public BackendUniform(UniformType type, uint binding, ResourceId resourceId, ResourceId secondaryResourceId = default)
    {
        Type = type;
        Binding = binding;
        ResourceId = resourceId;
        SecondaryResourceId = secondaryResourceId;
    }

    public UniformType Type { get; }
    public uint Binding { get; }
    public ResourceId ResourceId { get; }
    public ResourceId SecondaryResourceId { get; }
}

