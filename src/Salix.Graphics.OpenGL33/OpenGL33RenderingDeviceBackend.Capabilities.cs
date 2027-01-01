using Silk.NET.OpenGL;

namespace Salix.Graphics.OpenGL33;

internal sealed unsafe partial class OpenGL33RenderingDeviceBackend
{
    private GraphicsCapabilities GetCapabilities(int version)
    {
        bool anisotropy = version >= 46 || _gl.IsExtensionPresent("GL_ARB_texture_filter_anisotropic")
            || _gl.IsExtensionPresent("GL_EXT_texture_filter_anisotropic");
        int colorTargets = Math.Min(_gl.GetInteger(GLEnum.MaxColorAttachments), _gl.GetInteger(GLEnum.MaxDrawBuffers));
        return new GraphicsCapabilities(
            shaderFormat: ShaderFormat.Glsl330,
            maximumTexture2DSize: _gl.GetInteger(GLEnum.MaxTextureSize),
            maximumTexture3DSize: _gl.GetInteger(GLEnum.Max3DTextureSize),
            maximumTextureCubeSize: _gl.GetInteger(GLEnum.MaxCubeMapTextureSize),
            maximumTextureArrayLayers: _gl.GetInteger(GLEnum.MaxArrayTextureLayers),
            maximumColorAttachments: Math.Min(8, colorTargets),
            maximumVertexAttributes: _gl.GetInteger(GLEnum.MaxVertexAttribs),
            maximumUniformBufferSize: _gl.GetInteger(GLEnum.MaxUniformBlockSize),
            maximumFragmentTextureUnits: _gl.GetInteger(GLEnum.MaxTextureImageUnits),
            maximumAnisotropy: anisotropy ? _gl.GetFloat(GLEnum.MaxTextureMaxAnisotropy) : 1,
            supportsWireframe: true,
            supportsDepthClamp: true,
            supportsIndependentBlend: version >= 40 || _gl.IsExtensionPresent("GL_ARB_draw_buffers_blend"),
            supportsClampToBorder: true);
    }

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
        if (_hasInternalFormatQuery2)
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
            canFilterLinearly: sampling && (!_hasInternalFormatQuery2 || Query(GLEnum.Filter) != 0),
            canBlend: color && (!_hasInternalFormatQuery2 || Query(GLEnum.FramebufferBlend) != 0),
            canReadColor: rgba8 && !multisampled,
            canResolveColor: rgba8 && multisampled);

        int Query(GLEnum property)
        {
            _gl.GetInternalformat(target, native, property, 1, out int value);
            return value;
        }
    }

    private bool SupportsSampleCount(in TextureFormat format, InternalFormat native, bool depth)
    {
        int samples = (int)format.Samples;
        if (_hasInternalFormatQuery2)
        {
            const TextureTarget target = TextureTarget.Texture2DMultisample;
            _gl.GetInternalformat(target, native, GLEnum.NumSampleCounts, 1, out int count);
            if (count == 0) return false;
            Span<int> counts = stackalloc int[count];
            _gl.GetInternalformat(target, native, GLEnum.Samples, counts);
            return counts.Contains(samples);
        }

        // GL 3.3 may round up the requested count. A proxy tests this without replacing any texture binding.
        if (samples > GetMaximumSamples() || samples > _gl.GetInteger(depth ? GLEnum.MaxDepthTextureSamples : GLEnum.MaxColorTextureSamples))
        {
            return false;
        }
        const TextureTarget proxy = TextureTarget.ProxyTexture2DMultisample;
        _gl.TexImage2DMultisample(proxy, (uint)samples, native, (uint)format.Width, (uint)format.Height, true);
        _gl.GetTexLevelParameter(proxy, 0, GLEnum.TextureSamples, out int actualSamples);
        return actualSamples == samples;
    }
}
