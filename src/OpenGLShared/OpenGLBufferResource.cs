namespace Salix.Graphics.OpenGL;

internal sealed class OpenGLBufferResource : OpenGLResource
{
    public uint Handle;
    public BufferTargetARB Target;
    public uint SizeInBytes;
    public IndexBufferFormat IndexFormat;

    public override unsafe void Destroy(GL gl)
    {
        if (Handle == 0)
        {
            return;
        }

        uint handle = Handle;
        gl.DeleteBuffers(1, &handle);
        Handle = 0;
    }
}
