namespace Salix;

public sealed class ShaderProgram : GraphicsResource
{
    public ShaderProgram(RenderingDevice device, Shader vertexShader, Shader fragmentShader) : base(device)
    {
        Handle = device.Backend.ShaderProgramCreate(device.HandleOf(vertexShader), device.HandleOf(fragmentShader));
    }
}

