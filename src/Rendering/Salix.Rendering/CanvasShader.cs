namespace Salix.Rendering;

/// <summary>Owns a Canvas-compatible program and its reflected parameter layout.</summary>
public sealed class CanvasShader : IDisposable
{
    internal CanvasShader(ShaderProgram program, CanvasParameterLayout layout)
    {
        Program = program;
        Layout = layout;
    }

    public RenderingDevice Device => Program.Device;
    public bool IsDisposed => Program.IsDisposed;
    internal ShaderProgram Program { get; }
    internal CanvasParameterLayout Layout { get; }

    /// <summary>Creates an independent set of values for any material using this shader.</summary>
    public CanvasParameters CreateParameters()
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        return new CanvasParameters(this);
    }

    public void Dispose() => Program.Dispose();
}
