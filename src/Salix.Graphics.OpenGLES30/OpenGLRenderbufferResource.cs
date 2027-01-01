namespace Salix.Graphics.OpenGL;

internal sealed class OpenGLRenderbufferResource : OpenGLTextureResource
{
    public override void Attach(GL gl, FramebufferAttachment attachment)
        => gl.FramebufferRenderbuffer(FramebufferTarget.Framebuffer, attachment, RenderbufferTarget.Renderbuffer, Handle);

    public override void Destroy(GL gl)
    {
        gl.DeleteRenderbuffer(Handle);
        Handle = 0;
    }
}
