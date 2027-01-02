using System.Numerics;
using System.Runtime.CompilerServices;
using Salix.IO;
using Salix.Resource;

namespace Salix.Rendering;

/// <summary>Loads a Canvas program and its parameter layout from a .canvasshader package.</summary>
public sealed class CanvasShaderLoader
{
    private readonly ShaderProgramLoader _programs;

    public CanvasShaderLoader(RenderingDevice device)
    {
        _programs = new ShaderProgramLoader(device);
    }

    public CanvasShader Load<TKey>(TKey key, IBlobSource<TKey> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        byte[] package = source.ReadAllBytes(key);
        using BinaryReader reader = new(new MemoryStream(package, writable: false));
        CanvasParameterLayout layout = ReadLayout(reader);
        ShaderProgram program = _programs.LoadFromBytes(package.AsSpan((int)reader.BaseStream.Position));
        return new CanvasShader(program, layout);
    }

    private static CanvasParameterLayout ReadLayout(BinaryReader reader)
    {
        if (!reader.ReadBytes(4).AsSpan().SequenceEqual("S2D2"u8))
        {
            throw new InvalidDataException(SR.ShaderPackageInvalid);
        }

        int size = reader.ReadInt32();
        int count = reader.ReadInt32();
        if (size is < 0 or > 16384 || size % 16 != 0 || count < 0 || count > size / 4 || (size == 0) != (count == 0))
        {
            throw new InvalidDataException(SR.ShaderPackageInvalid);
        }

        HashSet<string> names = new(StringComparer.Ordinal);
        var fields = new CanvasParameterLayout.Field[count];
        var occupied = new bool[size / 4];
        for (int i = 0; i < count; i++)
        {
            string name = ReadName();
            string type = reader.ReadString();
            int offset = reader.ReadInt32();
            var (width, bind) = type switch
            {
                "float" => Number<float>(),
                "int" => Number<int>(),
                "float2" => Number<Vector2>(),
                "float3" => Number<Vector3>(),
                "float4" => Number<Vector4>(),
                _ => throw new InvalidDataException(SR.ShaderPackageInvalid)
            };
            int alignment = width == 12 ? 16 : width;
            if (offset < 0 || offset % alignment != 0 || offset > size - width || occupied.AsSpan(offset / 4, width / 4).Contains(true))
            {
                throw new InvalidDataException(SR.ShaderPackageInvalid);
            }
            occupied.AsSpan(offset / 4, width / 4).Fill(true);
            fields[i] = new(name, offset, bind);
        }

        int textureCount = reader.ReadInt32();
        if (textureCount is < 0 or > 15) throw new InvalidDataException(SR.ShaderPackageInvalid);
        string[] textures = new string[textureCount];
        for (int i = 0; i < textures.Length; i++) textures[i] = ReadName();

        return new CanvasParameterLayout(size, fields, textures);

        static (int, Func<CanvasParameters, int, object>) Number<T>() where T : unmanaged
            => (Unsafe.SizeOf<T>(), CanvasParameters.BindNumber<T>);

        string ReadName()
        {
            string name = reader.ReadString();
            if (string.IsNullOrWhiteSpace(name) || !names.Add(name)) throw new InvalidDataException(SR.ShaderPackageInvalid);
            return name;
        }
    }
}
