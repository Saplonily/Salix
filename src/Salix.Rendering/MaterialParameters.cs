using System.Runtime.InteropServices;

namespace Salix.Rendering;

/// <summary>A typed handle to one value in a specific parameter collection.</summary>
public abstract class MaterialParameter<T>
{
    internal MaterialParameter() { }

    public abstract T Value { get; set; }
}

/// <summary>Mutable CPU-side values for materials sharing a shader. Textures are borrowed.</summary>
public sealed class MaterialParameters
{
    private readonly Dictionary<string, object> _handles = new(StringComparer.Ordinal);
    private readonly Texture2D?[] _textures;

    internal MaterialParameters(Shader2D shader)
    {
        Shader = shader;
        Data = new byte[shader.BlockSize];
        _textures = new Texture2D?[shader.Textures.Length];
        foreach (Shader2D.Field field in shader.Fields)
        {
            _handles.Add(field.Name, field.Bind(this, field.Offset));
        }
        for (int i = 0; i < _textures.Length; i++)
        {
            _handles.Add(shader.Textures[i], new TextureParameter(this, i));
        }
    }

    public Shader2D Shader { get; }
    internal byte[] Data { get; }
    internal long Version { get; private set; }

    public MaterialParameter<T> Get<T>(string name)
    {
        if (!_handles.TryGetValue(name, out object? handle))
        {
            throw new ArgumentException(SR.ParameterUnknown(name), nameof(name));
        }
        return handle as MaterialParameter<T> ?? throw new ArgumentException(SR.ParameterTypeMismatch(name, typeof(T)), nameof(name));
    }

    public void Set<T>(string name, T value) => Get<T>(name).Value = value;

    internal Texture2D GetTexture(int index)
        => _textures[index] ?? throw new InvalidOperationException(SR.TextureParameterRequired(Shader.Textures[index]));

    internal static object BindNumber<T>(MaterialParameters owner, int offset) where T : unmanaged
        => new NumberParameter<T>(owner, offset);

    private sealed class NumberParameter<T> : MaterialParameter<T> where T : unmanaged
    {
        private readonly MaterialParameters _owner;
        private readonly int _offset;

        internal NumberParameter(MaterialParameters owner, int offset)
        {
            _owner = owner;
            _offset = offset;
        }

        public override T Value
        {
            get => MemoryMarshal.Read<T>(_owner.Data.AsSpan(_offset));
            set
            {
                MemoryMarshal.Write(_owner.Data.AsSpan(_offset), in value);
                _owner.Version++;
            }
        }
    }

    private sealed class TextureParameter : MaterialParameter<Texture2D>
    {
        private readonly MaterialParameters _owner;
        private readonly int _index;

        internal TextureParameter(MaterialParameters owner, int index)
        {
            _owner = owner;
            _index = index;
        }

        public override Texture2D Value
        {
            get => _owner.GetTexture(_index);
            set
            {
                ArgumentNullException.ThrowIfNull(value);
                ObjectDisposedException.ThrowIf(value.IsDisposed, value);
                if (value.Device != _owner.Shader.Device)
                {
                    throw new ArgumentException(SR.TextureFromAnotherDevice, nameof(value));
                }
                _owner._textures[_index] = value;
                _owner.Version++;
            }
        }
    }
}
