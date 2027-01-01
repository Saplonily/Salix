namespace Salix.Graphics.OpenGL;

internal sealed unsafe partial class OpenGLRenderingDeviceBackend
{
    private bool _hasInternalFormatQuery2;
    private bool _framebufferSrgbEnabled;
    private bool _multisampleEnabled;

    private GraphicsCapabilities InitializeDevice()
    {
        int version = _gl.GetInteger(GLEnum.MajorVersion) * 10 + _gl.GetInteger(GLEnum.MinorVersion);
        _hasInternalFormatQuery2 = version >= 43 || _gl.IsExtensionPresent("GL_ARB_internalformat_query2");
        // Filter across adjacent cube faces, as D3D11 does for linear cube sampling.
        _gl.Enable(EnableCap.TextureCubeMapSeamless);

        if (_screen.Srgb)
        {
            _gl.Enable(EnableCap.FramebufferSrgb);
        }
        else
        {
            _gl.Disable(EnableCap.FramebufferSrgb);
        }

        _framebufferSrgbEnabled = _screen.Srgb;
        _multisampleEnabled = _gl.IsEnabled(EnableCap.Multisample);
        return GetCapabilities(version);
    }

    public string BackendName => "OpenGL33";

    partial void ApplyFramebufferState(OpenGLFramebufferResource target)
    {
        ApplyFramebufferSrgb(target.Srgb);
        ApplyMultisample(target.SampleCount > 1);
    }

    private void ApplyFramebufferSrgb(bool enabled)
    {
        if (_framebufferSrgbEnabled == enabled)
        {
            return;
        }

        if (enabled)
        {
            _gl.Enable(EnableCap.FramebufferSrgb);
        }
        else
        {
            _gl.Disable(EnableCap.FramebufferSrgb);
        }

        _framebufferSrgbEnabled = enabled;
    }

    private void ApplyMultisample(bool enabled)
    {
        if (_multisampleEnabled == enabled)
        {
            return;
        }

        if (enabled)
        {
            _gl.Enable(EnableCap.Multisample);
        }
        else
        {
            _gl.Disable(EnableCap.Multisample);
        }

        _multisampleEnabled = enabled;
    }

    private void ApplyRasterizationState(OpenGLRenderPipelineResource pipeline)
    {
        _gl.PolygonMode(
            (GLEnum)TriangleFace.FrontAndBack,
            pipeline.Wireframe ? PolygonMode.Line : PolygonMode.Fill);

        if (pipeline.DepthClampEnabled)
        {
            _gl.Enable(EnableCap.DepthClamp);
        }
        else
        {
            _gl.Disable(EnableCap.DepthClamp);
        }
    }
}
