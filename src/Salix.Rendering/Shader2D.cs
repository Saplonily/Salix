namespace Salix.Rendering;

/// <summary>Owns a sprite-compatible program and its reflected material layout.</summary>
public sealed class Shader2D : IDisposable
{
    internal readonly record struct Field(string Name, int Offset, Func<MaterialParameters, int, object> Bind);

    internal Shader2D(ShaderProgram program, int blockSize, Field[] fields, string[] textures)
    {
        Program = program;
        BlockSize = blockSize;
        Fields = fields;
        Textures = textures;
    }

    public RenderingDevice Device => Program.Device;
    public bool IsDisposed => Program.IsDisposed;
    internal ShaderProgram Program { get; }
    internal int BlockSize { get; }
    internal Field[] Fields { get; }
    internal string[] Textures { get; }
    internal bool HasParameters => Fields.Length != 0 || Textures.Length != 0;

    public void Dispose() => Program.Dispose();
}
