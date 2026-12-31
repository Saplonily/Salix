namespace Salix;

public sealed class ShaderProgram : GraphicsResource
{
    public ShaderProgram(RenderingDevice device, in ShaderCode vertex, in ShaderCode fragment) : base(device)
    {
        if (vertex.Code.IsEmpty) throw new ArgumentException(SR.ShaderCodeEmpty, nameof(vertex));
        if (fragment.Code.IsEmpty) throw new ArgumentException(SR.ShaderCodeEmpty, nameof(fragment));
        Handle = device.Backend.ShaderProgramCreate(vertex, fragment);
    }
}

