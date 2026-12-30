using System.Numerics;
using System.Runtime.CompilerServices;
using Salix.Resource;

namespace Salix.Rendering;

/// <summary>Loads a compiled shader2D package, supplying the sprite vertex stage when omitted.</summary>
public sealed class Shader2DLoader
{
    internal static readonly EmbeddedResourceBlobSource BuiltIns = new(typeof(Shader2DLoader).Assembly, "Content/");
    private readonly RenderingDevice _device;

    public Shader2DLoader(RenderingDevice device)
    {
        ArgumentNullException.ThrowIfNull(device);
        _device = device;
    }

    public Shader2D Load<TKey>(TKey key, IBlobSource<TKey> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        byte[] package = source.ReadAllBytes(key);
        using BinaryReader reader = new(new MemoryStream(package, writable: false));
        if (!reader.ReadBytes(4).AsSpan().SequenceEqual("S2D1"u8))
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
        var fields = new Shader2D.Field[count];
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

        var vertex = ReadStage(optional: true);
        var fragment = ReadStage(optional: false);
        if (reader.BaseStream.Position != package.Length) throw new InvalidDataException(SR.ShaderPackageInvalid);
        using Shader vs = vertex.Code.IsEmpty
            ? new ShaderLoader(_device, ShaderStage.Vertex).Load("sprite_vs.spv", BuiltIns)
            : new Shader(_device, ShaderStage.Vertex, vertex.Code.Span, vertex.Entry);
        using Shader ps = new(_device, ShaderStage.Fragment, fragment.Code.Span, fragment.Entry);
        return new Shader2D(new ShaderProgram(_device, vs, ps), size, fields, textures);

        static (int, Func<MaterialParameters, int, object>) Number<T>() where T : unmanaged
            => (Unsafe.SizeOf<T>(), MaterialParameters.BindNumber<T>);

        string ReadName()
        {
            string name = reader.ReadString();
            if (string.IsNullOrWhiteSpace(name) || !names.Add(name)) throw new InvalidDataException(SR.ShaderPackageInvalid);
            return name;
        }

        (string Entry, ReadOnlyMemory<byte> Code) ReadStage(bool optional)
        {
            string entry = reader.ReadString();
            int length = reader.ReadInt32();
            int start = (int)reader.BaseStream.Position;
            if (optional && length == 0 && entry.Length == 0) return (entry, default);
            if (entry.Length == 0 || length <= 0 || length % 4 != 0 || length > package.Length - start)
            {
                throw new InvalidDataException(SR.ShaderPackageInvalid);
            }
            reader.BaseStream.Position += length;
            return (entry, package.AsMemory(start, length));
        }
    }
}
