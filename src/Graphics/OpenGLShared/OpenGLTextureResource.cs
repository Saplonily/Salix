namespace Salix.Graphics.OpenGL;

internal class OpenGLTextureResource : OpenGLResource
{
    public uint Handle;
    public TextureFormat Format;
    public TextureTarget Target;

    public int SampleCount => OpenGLConversions.GetSampleCount(Format.Samples);

    public bool IsMultisample => SampleCount > 1;

    public virtual unsafe void Attach(GL gl, FramebufferAttachment attachment)
        => gl.FramebufferTexture2D(FramebufferTarget.Framebuffer, attachment, Target, Handle, 0);

    public override void Destroy(GL gl)
    {
        if (Handle == 0)
        {
            return;
        }

        gl.DeleteTexture(Handle);
        Handle = 0;
    }
}
