namespace Salix.Graphics.OpenGL;

internal sealed class OpenGLBufferResource : OpenGLResource
{
    public uint Handle;
    public BufferTarget Target;
    public uint SizeInBytes;
    public IndexBufferFormat IndexFormat;

    public override void Destroy(GL gl)
    {
        if (Handle == 0)
        {
            return;
        }

        gl.DeleteBuffer(Handle);
        Handle = 0;
    }
}
