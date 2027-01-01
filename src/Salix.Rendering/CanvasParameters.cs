using System.Runtime.InteropServices;

namespace Salix.Rendering;

/// <summary>A typed handle to one value in a specific parameter collection.</summary>
public abstract class CanvasParameter<T>
{
    internal CanvasParameter() { }

    public abstract T Value { get; set; }
}

/// <summary>Mutable CPU-side values for materials sharing a shader. Textures are borrowed.</summary>
public sealed class CanvasParameters
{
    private readonly Dictionary<string, object> _handles = new(StringComparer.Ordinal);
    private readonly Texture2D?[] _textures;

    internal CanvasParameters(CanvasShader shader)
    {
        Shader = shader;
        CanvasParameterLayout layout = shader.Layout;
        Data = new byte[layout.BlockSize];
        _textures = new Texture2D?[layout.Textures.Length];
        foreach (CanvasParameterLayout.Field field in layout.Fields)
        {
            _handles.Add(field.Name, field.Bind(this));
        }
        for (int i = 0; i < _textures.Length; i++)
        {
            _handles.Add(layout.Textures[i], new TextureParameter(this, i));
        }
    }

    public CanvasShader Shader { get; }
    internal byte[] Data { get; }
    internal long Version { get; private set; }

    public CanvasParameter<T> Get<T>(string name)
    {
        if (!_handles.TryGetValue(name, out object? handle))
        {
            throw new ArgumentException(SR.ParameterUnknown(name), nameof(name));
        }
        return handle as CanvasParameter<T> ?? throw new ArgumentException(SR.ParameterTypeMismatch(name, typeof(T)), nameof(name));
    }

    public void Set<T>(string name, T value) => Get<T>(name).Value = value;

    internal Texture2D GetTexture(int index)
        => _textures[index] ?? throw new InvalidOperationException(SR.TextureParameterRequired(Shader.Layout.Textures[index]));

    internal static object BindNumber<T>(CanvasParameters owner, int offset) where T : unmanaged
        => new NumberParameter<T>(owner, offset);

    private sealed class NumberParameter<T> : CanvasParameter<T> where T : unmanaged
    {
        private readonly CanvasParameters _owner;
        private readonly int _offset;

        internal NumberParameter(CanvasParameters owner, int offset)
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

    private sealed class TextureParameter : CanvasParameter<Texture2D>
    {
        private readonly CanvasParameters _owner;
        private readonly int _index;

        internal TextureParameter(CanvasParameters owner, int index)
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
