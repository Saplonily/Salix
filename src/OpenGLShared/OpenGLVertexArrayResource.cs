namespace Salix.Graphics.OpenGL;

internal sealed class OpenGLVertexArrayResource : OpenGLResource
{
    public uint Handle;
    public uint VertexCount;

    public override unsafe void Destroy(GL gl)
    {
        if (Handle == 0)
        {
            return;
        }

        uint handle = Handle;
        gl.DeleteVertexArrays(1, &handle);
        Handle = 0;
    }
}
