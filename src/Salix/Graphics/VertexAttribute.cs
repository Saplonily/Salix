namespace Salix;

/// <summary>Describes a vertex attribute bound by shader input location, independent of attribute order.</summary>
public readonly record struct VertexAttribute(
    uint Location,
    DataFormat Format,
    uint OffsetInBytes,
    uint StrideInBytes,
    VertexFrequency Frequency = VertexFrequency.Vertex
);

