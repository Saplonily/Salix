namespace Salix.Graphics.OpenGL;

internal sealed unsafe partial class OpenGLRenderingDeviceBackend
{
    public TextureSupport GetTextureSupport(in TextureFormat format)
    {
        if ((format.Usage & TextureUsageBits.Storage) != 0) return default;
        bool depth = OpenGLConversions.IsDepthStencil(format.Format);
        if (depth && format.Type == TextureType.Texture3D) return default;

        bool color = (format.Usage & TextureUsageBits.ColorAttachment) != 0;
        bool sampling = (format.Usage & TextureUsageBits.Sampling) != 0;
        bool multisampled = format.Samples > TextureSamples.Samples1;
        TextureTarget target = multisampled ? TextureTarget.Texture2DMultisample : OpenGLConversions.ToTextureTarget(format.Type);
        InternalFormat native = OpenGLConversions.GetFormat(format.Format).InternalFormat;
        if (_gl.HasInternalFormatQuery2)
        {
            if (Query(GLEnum.InternalformatSupported) == 0) return default;
            if ((color || (format.Usage & TextureUsageBits.DepthStencilAttachment) != 0) && Query(GLEnum.FramebufferRenderable) == 0)
            {
                return default;
            }
        }
        else if (color && format.Format == DataFormat.R32G32B32Float)
        {
            // RGB32F is not a required color-renderable format in OpenGL 3.3.
            return default;
        }

        if (multisampled && !SupportsSampleCount(format, native, depth)) return default;
        bool rgba8 = color && OpenGLConversions.IsColorReadbackFormat(format.Format);
        return new TextureSupport(
            canFilterLinearly: sampling && (!_gl.HasInternalFormatQuery2 || Query(GLEnum.Filter) != 0),
            canBlend: color && (!_gl.HasInternalFormatQuery2 || Query(GLEnum.FramebufferBlend) != 0),
            canReadColor: rgba8 && !multisampled,
            canResolveColor: rgba8 && multisampled);

        int Query(GLEnum property) => _gl.GetInternalFormat((GLEnum)target, native, property);
    }

    private bool SupportsSampleCount(in TextureFormat format, InternalFormat native, bool depth)
    {
        int samples = (int)format.Samples;
        if (_gl.HasInternalFormatQuery2)
            return _gl.SupportsSampleCount((GLEnum)TextureTarget.Texture2DMultisample, native, samples);

        // GL 3.3 may round up the requested count. A proxy tests this without replacing any texture binding.
        if (samples > GetMaximumSamples() || samples > _gl.GetInteger(depth ? GLEnum.MaxDepthTextureSamples : GLEnum.MaxColorTextureSamples))
        {
            return false;
        }
        const TextureTarget proxy = TextureTarget.ProxyTexture2DMultisample;
        _gl.TexImage2DMultisample(proxy, samples, native, format.Width, format.Height);
        return _gl.GetTexLevelParameter(proxy, 0, GLEnum.TextureSamples) == samples;
    }
}
