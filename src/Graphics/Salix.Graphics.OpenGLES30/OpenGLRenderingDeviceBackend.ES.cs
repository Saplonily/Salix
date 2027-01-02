namespace Salix.Graphics.OpenGL;

internal sealed unsafe partial class OpenGLRenderingDeviceBackend
{
    public string BackendName => "OpenGLES30";

    private GraphicsCapabilities InitializeDevice()
    {
        ValidateSurface();
        return GetESLimits();
    }

    internal void ValidateSurface()
    {
        // A replacement surface can become current while the last pass still has an offscreen FBO bound.
        if (_boundFramebuffer != _screen.Handle) _gl.BindFramebuffer(FramebufferTarget.DrawFramebuffer, _screen.Handle);
        GLEnum actual = (GLEnum)_gl.GetFramebufferAttachmentParameter(FramebufferTarget.DrawFramebuffer,
            GLEnum.Back, GLEnum.FramebufferAttachmentColorEncoding);
        int sampleBuffers = _gl.GetInteger(GLEnum.SampleBuffers);
        if (_boundFramebuffer != _screen.Handle) _gl.BindFramebuffer(FramebufferTarget.DrawFramebuffer, _boundFramebuffer);
        CheckError("glGetFramebufferAttachmentParameteriv");

        GLEnum expected = _screen.Srgb ? GLEnum.Srgb : GLEnum.Linear;
        if (actual != expected) throw new SalixBackendException(SR.SurfaceEncodingMismatch(expected, actual));
        if (sampleBuffers != 0) throw new SalixBackendException(SR.SurfaceMultisampled);
    }
}
