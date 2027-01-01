namespace Salix.Rendering;

internal sealed class CanvasParameterLayout
{
    private readonly Field[] _fields;
    private readonly string[] _textures;

    internal CanvasParameterLayout(int blockSize, Field[] fields, string[] textures)
    {
        BlockSize = blockSize;
        _fields = fields;
        _textures = textures;
    }

    internal int BlockSize { get; }
    internal ReadOnlySpan<Field> Fields => _fields;
    internal ReadOnlySpan<string> Textures => _textures;
    internal bool HasParameters => _fields.Length != 0 || _textures.Length != 0;

    internal readonly struct Field
    {
        private readonly int _offset;
        private readonly Func<CanvasParameters, int, object> _bind;

        internal Field(string name, int offset, Func<CanvasParameters, int, object> bind)
        {
            Name = name;
            _offset = offset;
            _bind = bind;
        }

        internal string Name { get; }
        internal object Bind(CanvasParameters owner) => _bind(owner, _offset);
    }
}
