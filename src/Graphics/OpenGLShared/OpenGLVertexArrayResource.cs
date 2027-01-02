namespace Salix.Graphics.OpenGL;

internal sealed class OpenGLVertexArrayResource : OpenGLResource
{
    public uint Handle;
    public uint VertexCount;

    public override void Destroy(GL gl)
    {
        if (Handle == 0)
        {
            return;
        }

        gl.DeleteVertexArray(Handle);
        Handle = 0;
    }
}
