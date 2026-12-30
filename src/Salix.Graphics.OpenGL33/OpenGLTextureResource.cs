using Silk.NET.OpenGL;

namespace Salix.Graphics.OpenGL33;

internal sealed class OpenGLTextureResource : OpenGLResource
{
    public uint Handle;
    public TextureFormat Format;
    public TextureTarget Target;

    public int SampleCount => OpenGLConversions.GetSampleCount(Format.Samples);

    public bool IsMultisample => SampleCount > 1;

    public override unsafe void Destroy(GL gl)
    {
        if (Handle == 0)
        {
            return;
        }

        uint handle = Handle;
        gl.DeleteTextures(1, &handle);
        Handle = 0;
    }
}

