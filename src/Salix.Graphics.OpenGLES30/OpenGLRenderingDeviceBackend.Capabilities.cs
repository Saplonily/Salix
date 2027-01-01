namespace Salix.Graphics.OpenGL;

internal sealed unsafe partial class OpenGLRenderingDeviceBackend
{
    private int _maximumRenderbufferSize;
    private bool _floatLinear;
    private bool _floatColor;
    private bool _floatBlend;

    public TextureSupport GetTextureSupport(in TextureFormat format)
    {
        if ((format.Usage & TextureUsageBits.Storage) != 0) return default;
        bool depth = OpenGLConversions.IsDepthStencil(format.Format);
        if (depth && format.Type == TextureType.Texture3D) return default;

        bool color = (format.Usage & TextureUsageBits.ColorAttachment) != 0;
        bool sampling = (format.Usage & TextureUsageBits.Sampling) != 0;
        bool multisampled = format.Samples > TextureSamples.Samples1;
        bool floating = IsFloatColor(format.Format);
        if (color && floating && (!_floatColor || format.Format == DataFormat.R32G32B32Float)) return default;
        if (multisampled && !SupportsSampleCount(format)) return default;

        bool rgba8 = color && OpenGLConversions.IsColorReadbackFormat(format.Format);
        return new TextureSupport(
            canFilterLinearly: sampling && !depth && (!floating || _floatLinear),
            canBlend: color && (!floating || _floatBlend),
            canReadColor: rgba8 && !multisampled,
            canResolveColor: rgba8 && multisampled);
    }

    private bool SupportsSampleCount(in TextureFormat format)
    {
        if (format.Width > _maximumRenderbufferSize || format.Height > _maximumRenderbufferSize) return false;
        InternalFormat native = OpenGLConversions.GetFormat(format.Format).InternalFormat;
        _gl.GetInternalformat(GLEnum.Renderbuffer, native, GLEnum.NumSampleCounts, 1, out int count);
        if (count == 0) return false;
        Span<int> counts = stackalloc int[count];
        _gl.GetInternalformat(GLEnum.Renderbuffer, native, GLEnum.Samples, counts);
        return counts.Contains((int)format.Samples);
    }

    private static bool IsFloatColor(DataFormat format) => format is DataFormat.R32Float or DataFormat.R32G32Float
        or DataFormat.R32G32B32Float or DataFormat.R32G32B32A32Float;

    partial void ValidateTexture(in TextureFormat format)
    {
        if (!GetTextureSupport(format).CanCreate) throw new SalixBackendException(SR.TextureUnsupported(format));
    }

    partial void ValidateBlending(ReadOnlySpan<AttachmentFormat> attachments, ReadOnlySpan<PipelineColorBlendAttachment> blends)
    {
        if (_floatBlend) return;
        int colorIndex = 0;
        foreach (AttachmentFormat attachment in attachments)
        {
            if (OpenGLConversions.IsDepthStencil(attachment.Format)) continue;
            int index = blends.Length == 1 ? 0 : colorIndex;
            if (index < blends.Length && blends[index].EnableBlend && IsFloatColor(attachment.Format))
                throw new SalixBackendException(SR.FloatBlendUnsupported);
            colorIndex++;
        }
    }

    partial void ValidateAnisotropy(float maximum)
    {
        if (maximum > Capabilities.MaximumAnisotropy)
            throw new SalixBackendException(SR.AnisotropyUnsupported(maximum, Capabilities.MaximumAnisotropy));
    }

    partial void ValidateFiltering(in TextureFormat format, OpenGLSamplerResource? sampler)
    {
        if (!OpenGLConversions.IsDepthStencil(format.Format) && (_floatLinear || !IsFloatColor(format.Format))) return;
        if (sampler is null || sampler.State.MagnificationFilter == SamplerFilter.Linear
            || sampler.State.MinificationFilter == SamplerFilter.Linear
            || (format.Mipmaps > 1 && sampler.State.MipmapFilter == SamplerFilter.Linear))
            throw new SalixBackendException(SR.LinearFilterUnsupported(format.Format));
    }

    partial void CheckTextureAllocation(uint handle)
    {
        GLEnum error = _gl.GetError();
        if (error == GLEnum.NoError) return;
        _gl.DeleteTexture(handle);
        throw new SalixBackendException(SR.NativeOperationFailed("glTexImage", error));
    }

    static partial void PrepareUpload(ref OpenGLFormatDescription description, ref ReadOnlySpan<byte> data,
        int width, int height, int slices, bool allowEmpty)
    {
        // ES 3.0 does not guarantee BGRA uploads, particularly for sRGB storage.
        bool bgra = description.PixelFormat == PixelFormat.Bgra;
        if (bgra) description = description with { PixelFormat = PixelFormat.Rgba };
        if (allowEmpty && data.IsEmpty) return;

        long required = checked((long)width * height * slices * description.BytesPerPixel);
        if (data.Length < required) throw new SalixBackendException(SR.TextureDataIncomplete(required, data.Length));
        if (!bgra) return;
        byte[] rgba = data[..(int)required].ToArray();
        for (int i = 0; i < rgba.Length; i += 4)
            (rgba[i], rgba[i + 2]) = (rgba[i + 2], rgba[i]);
        data = rgba;
    }
}
