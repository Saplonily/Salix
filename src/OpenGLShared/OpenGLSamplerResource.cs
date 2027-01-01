namespace Salix.Graphics.OpenGL;

internal sealed class OpenGLSamplerResource : OpenGLResource
{
    public uint Handle;
    public SamplerState State;

    public override unsafe void Destroy(GL gl)
    {
        if (Handle == 0)
        {
            return;
        }

        uint handle = Handle;
        gl.DeleteSamplers(1, &handle);
        Handle = 0;
    }
}
