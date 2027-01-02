namespace Salix.Graphics.OpenGL;

internal sealed class OpenGLSamplerResource : OpenGLResource
{
    public uint Handle;
    public SamplerState State;

    public override void Destroy(GL gl)
    {
        if (Handle == 0)
        {
            return;
        }

        gl.DeleteSampler(Handle);
        Handle = 0;
    }
}
