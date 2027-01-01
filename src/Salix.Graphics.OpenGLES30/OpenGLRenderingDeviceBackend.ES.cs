namespace Salix.Graphics.OpenGL;

internal sealed unsafe partial class OpenGLRenderingDeviceBackend
{
    public string BackendName => "OpenGLES30";

    internal string? IndexedBlendSuffix { get; private set; }

    private GraphicsCapabilities InitializeDevice()
    {
        int version = _gl.GetInteger(GLEnum.MajorVersion) * 10 + _gl.GetInteger(GLEnum.MinorVersion);
        if (version < 30) throw new SalixBackendException(SR.ContextVersionUnsupported(_gl.GetStringS(StringName.Version)));
        ValidateSurface();

        if (version < 32)
        {
            if (_gl.IsExtensionPresent("GL_EXT_draw_buffers_indexed")) IndexedBlendSuffix = "EXT";
            else if (_gl.IsExtensionPresent("GL_OES_draw_buffers_indexed")) IndexedBlendSuffix = "OES";
        }

        _maximumRenderbufferSize = _gl.GetInteger(GLEnum.MaxRenderbufferSize);
        _floatLinear = _gl.IsExtensionPresent("GL_OES_texture_float_linear");
        _floatColor = version >= 32 || _gl.IsExtensionPresent("GL_EXT_color_buffer_float");
        _floatBlend = _gl.IsExtensionPresent("GL_EXT_float_blend");
        const GLEnum maxTextureMaxAnisotropyExt = (GLEnum)0x84FF;
        bool anisotropy = _gl.IsExtensionPresent("GL_EXT_texture_filter_anisotropic");
        return GetLimits(ShaderFormat.GlslEs300,
            maximumAnisotropy: anisotropy ? _gl.GetFloat(maxTextureMaxAnisotropyExt) : 1,
            supportsWireframe: false,
            supportsDepthClamp: _gl.IsExtensionPresent("GL_EXT_depth_clamp"),
            supportsIndependentBlend: version >= 32 || IndexedBlendSuffix is not null,
            supportsClampToBorder: version >= 32 || _gl.IsExtensionPresent("GL_EXT_texture_border_clamp")
                || _gl.IsExtensionPresent("GL_OES_texture_border_clamp"));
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
