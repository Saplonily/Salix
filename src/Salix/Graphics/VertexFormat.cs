namespace Salix;

/// <summary>An immutable, device-independent vertex layout. An empty layout permits procedural draws.</summary>
public sealed record VertexFormat
{
    private readonly VertexAttribute[] _attributes;
    private readonly int _hashCode;

    public VertexFormat(params ReadOnlySpan<VertexAttribute> attributes)
    {
        _attributes = attributes.ToArray();
        HashCode hash = new();
        foreach (VertexAttribute attribute in attributes)
        {
            hash.Add(attribute);
        }
        _hashCode = hash.ToHashCode();
    }

    public ReadOnlySpan<VertexAttribute> Attributes => _attributes;

    public bool Equals(VertexFormat? other) => ReferenceEquals(this, other) ||
        (other is not null && _hashCode == other._hashCode && Attributes.SequenceEqual(other.Attributes));

    public override int GetHashCode() => _hashCode;
}
