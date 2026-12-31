namespace Salix;

/// <summary>One stage's code, borrowed only for the duration of program creation.</summary>
public readonly ref struct ShaderCode
{
    private ShaderCode(ReadOnlySpan<byte> code, string entryPoint)
    {
        ArgumentException.ThrowIfNullOrEmpty(entryPoint);
        Code = code;
        EntryPoint = entryPoint;
    }

    public ReadOnlySpan<byte> Code { get; }
    public string EntryPoint { get; }

    public static ShaderCode FromSpirv(ReadOnlySpan<byte> spirv, string entryPoint = "main")
        => new(spirv, entryPoint);
}
