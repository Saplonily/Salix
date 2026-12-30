namespace Salix;

/// <summary>
/// Opaque GPU resource identifier. The high bits encode a generation and the low bits a slot index, so a released handle is never mistaken for a new resource.
/// </summary>
public readonly record struct ResourceId(ulong RawValue)
{
    public static readonly ResourceId Invalid = new(0);

    public bool IsValid => RawValue != 0;

    public override string ToString() => IsValid ? $"ResourceId(0x{RawValue:X16})" : "ResourceId(Invalid)";
}
