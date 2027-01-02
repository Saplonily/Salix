using System.Runtime.InteropServices;

namespace Salix.Graphics.OpenGL;

internal sealed unsafe partial class GL
{
    private delegate* unmanaged<int, uint*, void> _genRenderbuffers;
    private delegate* unmanaged<int, uint*, void> _deleteRenderbuffers;
    private delegate* unmanaged<FramebufferTarget, FramebufferAttachment, RenderbufferTarget, uint, void> _framebufferRenderbuffer;
    private delegate* unmanaged<RenderbufferTarget, GLEnum, int*, void> _getRenderbufferParameteriv;
    private delegate* unmanaged<FramebufferTarget, GLEnum, GLEnum, int*, void> _getFramebufferAttachmentParameteriv;
    internal delegate* unmanaged<RenderbufferTarget, uint, void> BindRenderbuffer;
    internal delegate* unmanaged<RenderbufferTarget, int, InternalFormat, int, int, void> RenderbufferStorageMultisample;
    internal delegate* unmanaged<GLEnum> GetError;

    internal float MaximumAnisotropy { get; private set; }
    internal bool SupportsFloatLinear { get; private set; }
    internal bool SupportsFloatColor { get; private set; }
    internal bool SupportsFloatBlend { get; private set; }
    internal bool SupportsDepthClamp { get; private set; }
    internal bool SupportsClampToBorder { get; private set; }

    partial void ValidateVersion(int version, Func<string, nint> load)
    {
        if (version >= 30) return;
        var getString = (delegate* unmanaged<StringName, byte*>)load("glGetString");
        throw new SalixBackendException(SR.ContextVersionUnsupported(Marshal.PtrToStringUTF8((nint)getString(StringName.Version))!));
    }

    private void LoadProfile(Func<string, nint> load, int version, HashSet<string> extensions)
    {
        _genRenderbuffers = (delegate* unmanaged<int, uint*, void>)load("glGenRenderbuffers");
        _deleteRenderbuffers = (delegate* unmanaged<int, uint*, void>)load("glDeleteRenderbuffers");
        _framebufferRenderbuffer = (delegate* unmanaged<FramebufferTarget, FramebufferAttachment, RenderbufferTarget, uint, void>)load("glFramebufferRenderbuffer");
        _getRenderbufferParameteriv = (delegate* unmanaged<RenderbufferTarget, GLEnum, int*, void>)load("glGetRenderbufferParameteriv");
        _getFramebufferAttachmentParameteriv = (delegate* unmanaged<FramebufferTarget, GLEnum, GLEnum, int*, void>)load("glGetFramebufferAttachmentParameteriv");
        BindRenderbuffer = (delegate* unmanaged<RenderbufferTarget, uint, void>)load("glBindRenderbuffer");
        RenderbufferStorageMultisample = (delegate* unmanaged<RenderbufferTarget, int, InternalFormat, int, int, void>)load("glRenderbufferStorageMultisample");
        GetError = (delegate* unmanaged<GLEnum>)load("glGetError");
        LoadInternalFormatQuery(load);

        // EGL can return non-null addresses for unsupported core or extension entry points.
        if (version >= 32) LoadIndexedBlend(load, "");
        else if (extensions.Contains("GL_EXT_draw_buffers_indexed")) LoadIndexedBlend(load, "EXT");
        else if (extensions.Contains("GL_OES_draw_buffers_indexed")) LoadIndexedBlend(load, "OES");

        MaximumAnisotropy = extensions.Contains("GL_EXT_texture_filter_anisotropic") ? GetFloat(GLEnum.MaxTextureMaxAnisotropy) : 1;
        SupportsFloatLinear = extensions.Contains("GL_OES_texture_float_linear");
        SupportsFloatColor = version >= 32 || extensions.Contains("GL_EXT_color_buffer_float");
        SupportsFloatBlend = extensions.Contains("GL_EXT_float_blend");
        SupportsDepthClamp = extensions.Contains("GL_EXT_depth_clamp");
        SupportsClampToBorder = version >= 32 || extensions.Contains("GL_EXT_texture_border_clamp")
            || extensions.Contains("GL_OES_texture_border_clamp");
    }

    internal uint GenRenderbuffer() => Generate(_genRenderbuffers);
    internal void DeleteRenderbuffer(uint handle) => _deleteRenderbuffers(1, &handle);

    internal void FramebufferRenderbuffer(FramebufferTarget target, FramebufferAttachment attachment, RenderbufferTarget renderbufferTarget, uint handle)
        => _framebufferRenderbuffer(target, attachment, renderbufferTarget, handle);

    internal int GetRenderbufferParameter(RenderbufferTarget target, GLEnum property)
    {
        int value;
        _getRenderbufferParameteriv(target, property, &value);
        return value;
    }

    internal int GetFramebufferAttachmentParameter(FramebufferTarget target, GLEnum attachment, GLEnum property)
    {
        int value;
        _getFramebufferAttachmentParameteriv(target, attachment, property, &value);
        return value;
    }
}
