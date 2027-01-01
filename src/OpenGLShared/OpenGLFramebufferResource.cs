namespace Salix.Graphics.OpenGL;

internal sealed class OpenGLFramebufferResource : OpenGLResource
{
    public uint Handle;
    public required FramebufferFormat Format;
    public int Width;
    public int Height;
    public int SampleCount = 1;
    public bool Srgb;

    // GL row zero holds the public top row when the vertex shader reflects clip-space Y.
    public required bool TopRowFirst;

    /// <summary>Color attachment resource ids in color-index order; depth and stencil attachments are not included.</summary>
    public ResourceId[] ColorAttachmentIds = [];

    /// <summary>The draw buffer selection installed when the framebuffer was created, restored after a resolve.</summary>
    public DrawBufferMode[] DrawBuffers = [];

    public override unsafe void Destroy(GL gl)
    {
        if (Handle == 0)
        {
            return;
        }

        uint handle = Handle;
        gl.DeleteFramebuffers(1, &handle);
        Handle = 0;
    }
}
