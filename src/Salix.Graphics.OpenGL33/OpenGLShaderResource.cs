using Silk.NET.OpenGL;

namespace Salix.Graphics.OpenGL33;

internal sealed class OpenGLShaderResource : OpenGLResource
{
    public uint Handle;
    public ShaderStage Stage;
    public (string Name, int TextureSlot, int SamplerSlot)[] Samplers = [];

    public override void Destroy(GL gl)
    {
        if (Handle == 0)
        {
            return;
        }

        gl.DeleteShader(Handle);
        Handle = 0;
    }
}

