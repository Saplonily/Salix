using System.Buffers.Binary;
using System.Text;
using System.Text.Unicode;
using Salix.IO;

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
        if (!package.StartsWith("SSP2"u8)) throw new InvalidDataException(SR.ShaderProgramInvalid);
        package = package[4..];
        int count = ReadInt(ref package);
        if (count == 0) throw new InvalidDataException(SR.ShaderProgramInvalid);

        ShaderFormat? required = _device.Capabilities.ShaderFormat;
        ShaderFormat selected = default;
        ReadOnlySpan<byte> payload = default;
        int previous = 0;
        for (int i = 0; i < count; i++)
        {
            int id = ReadInt(ref package);
            if (id <= previous) throw new InvalidDataException(SR.ShaderProgramInvalid);
            previous = id;
            ReadOnlySpan<byte> variant = ReadBlock(ref package);
            ShaderFormat format = (ShaderFormat)id;
            if (required == format || (required is null && payload.IsEmpty && Enum.IsDefined(format)))
            {
                selected = format;
                payload = variant;
            }
        }
        if (!package.IsEmpty) throw new InvalidDataException(SR.ShaderProgramInvalid);
        if (payload.IsEmpty) throw new InvalidDataException(required is null
            ? SR.ShaderProgramInvalid : SR.ShaderFormatMissing(required.Value));

        ShaderProgramCode code;
        try
        {
            code = ReadCode(selected, payload);
        }
        catch (ArgumentException error)
        {
            throw new InvalidDataException(SR.ShaderProgramInvalid, error);
        }
        return new ShaderProgram(_device, code);
    }

    private static ShaderProgramCode ReadCode(ShaderFormat format, ReadOnlySpan<byte> payload)
    {
        ReadOnlySpan<byte> vertex = ReadBlock(ref payload);
        ReadOnlySpan<byte> fragment = ReadBlock(ref payload);
        ShaderUniformBlockBinding[] blocks = new ShaderUniformBlockBinding[ReadCount(ref payload, 2)];
        for (int i = 0; i < blocks.Length; i++)
        {
            blocks[i] = new(ReadName(ref payload), ReadInt(ref payload));
        }
        ShaderSamplerBinding[] samplers = new ShaderSamplerBinding[ReadCount(ref payload, 3)];
        for (int i = 0; i < samplers.Length; i++)
        {
            samplers[i] = new(ReadName(ref payload), ReadInt(ref payload), ReadInt(ref payload));
        }
        if (!payload.IsEmpty) throw new InvalidDataException(SR.ShaderProgramInvalid);
        return new ShaderProgramCode(format, vertex, fragment, blocks, samplers);
    }

    private static int ReadCount(ref ReadOnlySpan<byte> data, int integersPerBinding)
    {
        int count = ReadInt(ref data);
        // Each binding also needs at least one byte for its name. Bound allocations before decoding.
        if (count > data.Length / (integersPerBinding * sizeof(int) + 1)) throw new InvalidDataException(SR.ShaderProgramInvalid);
        return count;
    }

    private static int ReadInt(ref ReadOnlySpan<byte> data)
    {
        if (!BinaryPrimitives.TryReadInt32LittleEndian(data, out int value) || value < 0)
            throw new InvalidDataException(SR.ShaderProgramInvalid);
        data = data[sizeof(int)..];
        return value;
    }

    private static string ReadName(ref ReadOnlySpan<byte> data)
    {
        ReadOnlySpan<byte> bytes = ReadBlock(ref data);
        if (!Utf8.IsValid(bytes)) throw new InvalidDataException(SR.ShaderProgramInvalid);
        return Encoding.UTF8.GetString(bytes);
    }

    private static ReadOnlySpan<byte> ReadBlock(scoped ref ReadOnlySpan<byte> data)
    {
        int length = ReadInt(ref data);
        if (length == 0 || length > data.Length) throw new InvalidDataException(SR.ShaderProgramInvalid);
        ReadOnlySpan<byte> block = data[..length];
        data = data[length..];
        return block;
    }
}
