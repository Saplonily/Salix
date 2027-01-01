namespace Salix.Graphics.OpenGL;

internal sealed unsafe partial class OpenGLRenderingDeviceBackend
{
    private ResourceId AllocateMultisampleTexture(in TextureFormat format, int sampleCount)
    {
        ValidateTexture(format);
        InternalFormat native = OpenGLConversions.GetFormat(format.Format).InternalFormat;
        const RenderbufferTarget target = RenderbufferTarget.Renderbuffer;
        uint handle = _gl.GenRenderbuffer();
        try
        {
            _gl.BindRenderbuffer(target, handle);
            _gl.RenderbufferStorageMultisample(target, (uint)sampleCount, native, (uint)format.Width, (uint)format.Height);
            CheckError("glRenderbufferStorageMultisample");
            int actual = _gl.GetRenderbufferParameter(target, GLEnum.RenderbufferSamples);
            if (actual != sampleCount) throw new SalixBackendException(SR.MultisampleSampleCountUnavailable(sampleCount, actual));
            return _resources.Add(new OpenGLRenderbufferResource { Handle = handle, Format = format });
        }
        catch
        {
            _gl.DeleteRenderbuffer(handle);
            throw;
        }
    }

    private void ResolveColor(
        OpenGLFramebufferResource sourceFramebuffer,
        int sourceColorAttachmentIndex,
        OpenGLTextureResource sourceAttachment,
        OpenGLFramebufferResource destinationFramebuffer,
        int destinationColorAttachmentIndex)
    {
        // ES requires draw buffer i to be NONE or COLOR_ATTACHMENTi, including for blits.
        Span<DrawBufferMode> buffers = stackalloc DrawBufferMode[destinationColorAttachmentIndex + 1];
        buffers.Fill(DrawBufferMode.None);
        buffers[destinationColorAttachmentIndex] = ToDrawBufferMode(destinationColorAttachmentIndex);
        _gl.BindFramebuffer(FramebufferTarget.ReadFramebuffer, sourceFramebuffer.Handle);
        _gl.BindFramebuffer(FramebufferTarget.DrawFramebuffer, destinationFramebuffer.Handle);
        ReadBufferMode previousReadBuffer = (ReadBufferMode)_gl.GetInteger(GLEnum.ReadBuffer);
        try
        {
            if (_scissorEnabled) _gl.Disable(EnableCap.ScissorTest);
            _gl.ReadBuffer(ToReadBufferMode(sourceColorAttachmentIndex));
            _gl.DrawBuffers(buffers);
            _gl.BlitFramebuffer(0, 0, sourceFramebuffer.Width, sourceFramebuffer.Height,
                0, 0, destinationFramebuffer.Width, destinationFramebuffer.Height,
                ClearBufferMask.ColorBufferBit, BlitFramebufferFilter.Nearest);
            CheckError("glBlitFramebuffer");
        }
        finally
        {
            _gl.DrawBuffers(destinationFramebuffer.DrawBuffers);
            _gl.ReadBuffer(previousReadBuffer);
            if (_scissorEnabled) _gl.Enable(EnableCap.ScissorTest);
            _gl.BindFramebuffer(FramebufferTarget.Framebuffer, _boundFramebuffer);
        }
    }
}
