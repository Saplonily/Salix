using Silk.NET.OpenGL;

namespace Salix.Graphics.OpenGL33;

internal sealed class OpenGLShaderProgramResource : OpenGLResource
{
    public uint Handle;

    public (int Location, int TextureSlot, int SamplerSlot)[] Samplers = [];

    /// <summary>Number of uniform blocks declared by the program, used to validate binding coverage while drawing.</summary>
    public int UniformBlockCount;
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

