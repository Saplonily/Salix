namespace Salix.Graphics.OpenGL;

internal sealed class OpenGLUniformSetResource : OpenGLResource
{
    public BackendUniform[] Uniforms = [];
    public uint SetIndex;

    public override void Destroy(GL gl)
    {
    }
}
