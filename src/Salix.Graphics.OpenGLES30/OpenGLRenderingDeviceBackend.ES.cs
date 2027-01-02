namespace Salix.Graphics.OpenGL;

internal sealed unsafe partial class OpenGLRenderingDeviceBackend
{
    public string BackendName => "OpenGLES30";

    private GraphicsCapabilities InitializeDevice()
    {
        ValidateSurface();
        _maximumRenderbufferSize = _gl.GetInteger(GLEnum.MaxRenderbufferSize);
        return GetLimits(ShaderFormat.GlslEs300, _gl.MaximumAnisotropy, supportsWireframe: false,
            supportsDepthClamp: _gl.SupportsDepthClamp, supportsIndependentBlend: _gl.SupportsIndependentBlend,
            supportsClampToBorder: _gl.SupportsClampToBorder);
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

    private void ApplyRasterizationState(OpenGLRenderPipelineResource pipeline)
    {
        if (!Capabilities.SupportsDepthClamp) return;
        if (pipeline.DepthClampEnabled) _gl.Enable(EnableCap.DepthClamp);
        else _gl.Disable(EnableCap.DepthClamp);
    }

    private void CheckError(string operation)
    {
        GLEnum error = _gl.GetError();
        if (error != GLEnum.NoError) throw new SalixBackendException(SR.NativeOperationFailed(operation, error));
    }
}
