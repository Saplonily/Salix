namespace Salix;

/// <summary>Description of a single attribute in a vertex format.</summary>
public readonly record struct VertexAttribute(
    uint Location,
    string SemanticName,
    uint SemanticIndex,
    DataFormat Format,
    uint OffsetInBytes,
    uint StrideInBytes,
    VertexFrequency Frequency = VertexFrequency.Vertex
);

