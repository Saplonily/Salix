using System.Buffers.Binary;
using System.Text;
using System.Text.Unicode;

namespace Salix.Resource;

/// <summary>Creates a caller-owned program from a compiled .shader package.</summary>
public sealed class ShaderProgramLoader
{
    private readonly RenderingDevice _device;

    public ShaderProgramLoader(RenderingDevice device)
    {
        ArgumentNullException.ThrowIfNull(device);
        _device = device;
    }

    public ShaderProgram Load<TKey>(TKey key, IBlobSource<TKey> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return LoadFromBytes(source.ReadAllBytes(key));
    }

    public ShaderProgram LoadFromBytes(ReadOnlySpan<byte> package)
    {
        if (!package.StartsWith("SSP1"u8)) throw new InvalidDataException(SR.ShaderProgramInvalid);
        package = package[4..];
        ShaderCode vertex = ReadStage(ref package);
        ShaderCode fragment = ReadStage(ref package);
        if (!package.IsEmpty) throw new InvalidDataException(SR.ShaderProgramInvalid);
        return new ShaderProgram(_device, vertex, fragment);
    }

    private static ShaderCode ReadStage(ref ReadOnlySpan<byte> package)
    {
        ReadOnlySpan<byte> entry = ReadBlock(ref package);
        ReadOnlySpan<byte> spirv = ReadBlock(ref package);
        if (!Utf8.IsValid(entry) || entry.Contains((byte)0) || spirv.Length % 4 != 0 ||
            !BinaryPrimitives.TryReadUInt32LittleEndian(spirv, out uint magic) || magic != 0x07230203)
        {
            throw new InvalidDataException(SR.ShaderProgramInvalid);
        }
        return ShaderCode.FromSpirv(spirv, Encoding.UTF8.GetString(entry));
    }

    private static ReadOnlySpan<byte> ReadBlock(ref ReadOnlySpan<byte> package)
    {
        if (!BinaryPrimitives.TryReadInt32LittleEndian(package, out int length) || length <= 0 || length > package.Length - sizeof(int))
        {
            throw new InvalidDataException(SR.ShaderProgramInvalid);
        }
        ReadOnlySpan<byte> block = package.Slice(sizeof(int), length);
        package = package[(sizeof(int) + length)..];
        return block;
    }
}
