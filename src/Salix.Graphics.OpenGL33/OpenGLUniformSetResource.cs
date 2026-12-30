using Silk.NET.OpenGL;

namespace Salix.Graphics.OpenGL33;

internal sealed class OpenGLUniformSetResource : OpenGLResource
{
    public BackendUniform[] Uniforms = [];
    public uint SetIndex;

    public override void Destroy(GL gl)
    {
    }
}

