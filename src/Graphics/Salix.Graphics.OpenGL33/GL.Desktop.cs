namespace Salix.Graphics.OpenGL;

internal sealed unsafe partial class GL
{
    private delegate* unmanaged<EnableCap, byte> _isEnabled;
    private delegate* unmanaged<TextureTarget, int, InternalFormat, int, int, byte, void> _texImage2DMultisample;
    private delegate* unmanaged<TextureTarget, int, GLEnum, int*, void> _getTexLevelParameteriv;
    internal delegate* unmanaged<TriangleFace, PolygonMode, void> PolygonMode;
    internal delegate* unmanaged<DrawBufferMode, void> DrawBuffer;

    internal float MaximumAnisotropy { get; private set; }
    internal bool HasInternalFormatQuery2 => _getInternalformativ != null;

    private void LoadProfile(Func<string, nint> load, int version, HashSet<string> extensions)
    {
        _isEnabled = (delegate* unmanaged<EnableCap, byte>)load("glIsEnabled");
        _texImage2DMultisample = (delegate* unmanaged<TextureTarget, int, InternalFormat, int, int, byte, void>)load("glTexImage2DMultisample");
        _getTexLevelParameteriv = (delegate* unmanaged<TextureTarget, int, GLEnum, int*, void>)load("glGetTexLevelParameteriv");
        PolygonMode = (delegate* unmanaged<TriangleFace, PolygonMode, void>)load("glPolygonMode");
        DrawBuffer = (delegate* unmanaged<DrawBufferMode, void>)load("glDrawBuffer");

        if (version >= 43 || extensions.Contains("GL_ARB_internalformat_query2")) LoadInternalFormatQuery(load);
        if (version >= 40 || extensions.Contains("GL_ARB_draw_buffers_blend")) LoadIndexedBlend(load, "");
        bool anisotropy = version >= 46 || extensions.Contains("GL_ARB_texture_filter_anisotropic")
            || extensions.Contains("GL_EXT_texture_filter_anisotropic");
        MaximumAnisotropy = anisotropy ? GetFloat(GLEnum.MaxTextureMaxAnisotropy) : 1;
    }

    internal bool IsEnabled(EnableCap cap) => _isEnabled(cap) != 0;

    internal void TexImage2DMultisample(TextureTarget target, int samples, InternalFormat format, int width, int height)
        => _texImage2DMultisample(target, samples, format, width, height, 1);

    internal int GetTexLevelParameter(TextureTarget target, int level, GLEnum property)
    {
        int value;
        _getTexLevelParameteriv(target, level, property, &value);
        return value;
    }
}
