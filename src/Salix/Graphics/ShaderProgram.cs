namespace Salix;

public sealed class ShaderProgram : GraphicsResource
{
    public ShaderProgram(RenderingDevice device, in ShaderProgramCode code) : base(device)
    {
        if (code.Vertex.IsEmpty) throw new ArgumentException(SR.ShaderCodeInvalid, nameof(code));
        if (device.Capabilities.ShaderFormat is ShaderFormat required && code.Format != required)
            throw new ArgumentException(SR.ShaderFormatMismatch(required, code.Format), nameof(code));
        Handle = device.Backend.ShaderProgramCreate(code);
    }
}

