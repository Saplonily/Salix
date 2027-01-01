namespace Salix.Graphics.OpenGL;

internal sealed class OpenGLShaderProgramResource : OpenGLResource
{
    public uint Handle;

    public (int Location, int TextureSlot, int SamplerSlot)[] Samplers = [];

    public int RequiredBufferCount;
    public int TargetYSignLocation;

    public override void Destroy(GL gl)
    {
        if (Handle == 0)
        {
            return;
        }

        gl.DeleteProgram(Handle);
        Handle = 0;
    }
}
