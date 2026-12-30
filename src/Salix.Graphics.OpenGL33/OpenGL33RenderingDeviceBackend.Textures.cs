using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Silk.NET.OpenGL;
using GLUniformType = Silk.NET.OpenGL.UniformType;

namespace Salix.Graphics.OpenGL33;

internal sealed unsafe partial class OpenGL33RenderingDeviceBackend : IRenderingDeviceBackend, IDisposable
{
    public ResourceId TextureCreate(in TextureFormat format, ReadOnlySpan<byte> initialData)
    {
        int sampleCount = OpenGLConversions.GetSampleCount(format.Samples);

        if (sampleCount > 1)
        {
            return CreateMultisampleTexture(format, sampleCount, initialData);
        }

        TextureTarget target = OpenGLConversions.ToTextureTarget(format.Type);
        OpenGLFormatDescription description = OpenGLConversions.GetFormat(format.Format);
        int levelCount = Math.Max(1, format.Mipmaps);
        if (format.Type == TextureType.TextureCube && !initialData.IsEmpty &&
            initialData.Length < checked(6L * format.Width * format.Height * description.BytesPerPixel))
        {
            throw new SalixBackendException(SR.CubeInitialDataIncomplete);
        }

        var handle = 0u;
        _gl.GenTextures(1, &handle);

        _gl.BindTexture(target, handle);
        _gl.PixelStore(PixelStoreParameter.UnpackAlignment, 1);

        fixed (byte* initialPointer = initialData)
        {
            for (int level = 0; level < levelCount; level++)
            {
                void* data = level == 0 ? initialPointer : null;
                int width = Math.Max(1, format.Width >> level);
                int height = Math.Max(1, format.Height >> level);

                switch (format.Type)
                {
                case TextureType.Texture2D:
                    _gl.TexImage2D(
                        (GLEnum)target,
                        level,
                        (int)description.InternalFormat,
                        (uint)width,
                        (uint)height,
                        0,
                        (GLEnum)description.PixelFormat,
                        (GLEnum)description.PixelType,
                        data);
                    break;

                case TextureType.TextureCube:
                    int faceByteCount = width * height * description.BytesPerPixel;
                    for (int face = 0; face < 6; face++)
                    {
                        _gl.TexImage2D(
                            (GLEnum)TextureTarget.TextureCubeMapPositiveX + face,
                            level,
                            (int)description.InternalFormat,
                            (uint)width,
                            (uint)height,
                            0,
                            (GLEnum)description.PixelFormat,
                            (GLEnum)description.PixelType,
                            data == null ? null : (byte*)data + face * faceByteCount);
                    }

                    break;

                case TextureType.Texture3D:
                {
                    int depth = Math.Max(1, format.Depth >> level);
                    _gl.TexImage3D(
                        (GLEnum)target,
                        level,
                        (int)description.InternalFormat,
                        (uint)width,
                        (uint)height,
                        (uint)depth,
                        0,
                        (GLEnum)description.PixelFormat,
                        (GLEnum)description.PixelType,
                        data);
                    break;
                }

                case TextureType.Texture2DArray:
                    _gl.TexImage3D(
                        (GLEnum)target,
                        level,
                        (int)description.InternalFormat,
                        (uint)width,
                        (uint)height,
                        (uint)format.ArrayLayers,
                        0,
                        (GLEnum)description.PixelFormat,
                        (GLEnum)description.PixelType,
                        data);
                    break;
                }
            }
        }

        // Limit mipmap completeness and sampling to the levels actually allocated for this texture.
        _gl.TexParameter(target, TextureParameterName.TextureMaxLevel, levelCount - 1);

        int minFilterDefault = (int)TextureMinFilter.Linear;
        int magFilterDefault = (int)TextureMagFilter.Linear;
        int clampToEdgeWrap = (int)TextureWrapMode.ClampToEdge;

        _gl.TexParameterI(target, TextureParameterName.TextureMinFilter, in minFilterDefault);
        _gl.TexParameterI(target, TextureParameterName.TextureMagFilter, in magFilterDefault);
        _gl.TexParameterI(target, TextureParameterName.TextureWrapS, in clampToEdgeWrap);
        _gl.TexParameterI(target, TextureParameterName.TextureWrapT, in clampToEdgeWrap);
        _gl.TexParameterI(target, TextureParameterName.TextureWrapR, in clampToEdgeWrap);

        return _resources.Add(new OpenGLTextureResource { Handle = handle, Format = format, Target = target });
    }

    public void TextureUpdate(ResourceId texture, uint layer, uint mipmap, ReadOnlySpan<byte> data)
    {
        OpenGLTextureResource resource = Get<OpenGLTextureResource>(texture);

        if (resource.IsMultisample)
        {
            throw new SalixBackendException(SR.MultisampleTextureCannotUpdate);
        }

        OpenGLFormatDescription description = OpenGLConversions.GetFormat(resource.Format.Format);
        int level = (int)mipmap;
        int width = Math.Max(1, resource.Format.Width >> level);
        int height = Math.Max(1, resource.Format.Height >> level);

        _gl.BindTexture(resource.Target, resource.Handle);
        _gl.PixelStore(PixelStoreParameter.UnpackAlignment, 1);

        fixed (byte* pointer = data)
        {
            switch (resource.Format.Type)
            {
            case TextureType.Texture2D:
                _gl.TexSubImage2D(
                    (GLEnum)resource.Target,
                    level,
                    0,
                    0,
                    (uint)width,
                    (uint)height,
                    (GLEnum)description.PixelFormat,
                    (GLEnum)description.PixelType,
                    pointer);
                break;

            case TextureType.TextureCube:
                _gl.TexSubImage2D(
                    (GLEnum)TextureTarget.TextureCubeMapPositiveX + (int)layer,
                    level,
                    0,
                    0,
                    (uint)width,
                    (uint)height,
                    (GLEnum)description.PixelFormat,
                    (GLEnum)description.PixelType,
                    pointer);
                break;

            case TextureType.Texture2DArray:
                _gl.TexSubImage3D(
                    (GLEnum)resource.Target,
                    level,
                    0,
                    0,
                    (int)layer,
                    (uint)width,
                    (uint)height,
                    1,
                    (GLEnum)description.PixelFormat,
                    (GLEnum)description.PixelType,
                    pointer);
                break;

            case TextureType.Texture3D:
            {
                int depth = Math.Max(1, resource.Format.Depth >> level);
                _gl.TexSubImage3D(
                    (GLEnum)resource.Target,
                    level,
                    0,
                    0,
                    0,
                    (uint)width,
                    (uint)height,
                    (uint)depth,
                    (GLEnum)description.PixelFormat,
                    (GLEnum)description.PixelType,
                    pointer);
                break;
            }
            }
        }
    }

    private ResourceId CreateMultisampleTexture(in TextureFormat format, int sampleCount, ReadOnlySpan<byte> initialData)
    {
        if (format.Type != TextureType.Texture2D || format.Mipmaps > 1 || format.ArrayLayers > 1 || format.Depth > 1)
        {
            throw new SalixBackendException(SR.MultisampleTextureShape);
        }

        TextureUsageBits requiredUsage = OpenGLConversions.IsDepthStencil(format.Format)
            ? TextureUsageBits.DepthStencilAttachment
            : TextureUsageBits.ColorAttachment;

        if (format.Usage != requiredUsage)
        {
            throw new SalixBackendException(SR.MultisampleTextureAttachmentOnly);
        }

        if (!initialData.IsEmpty)
        {
            throw new SalixBackendException(SR.MultisampleTextureInitialData);
        }

        int maximumSamples = GetMaximumSamples();
        if (sampleCount > maximumSamples)
        {
            throw new SalixBackendException(SR.MultisampleSampleCountUnsupported(sampleCount, maximumSamples));
        }

        OpenGLFormatDescription description = OpenGLConversions.GetFormat(format.Format);
        var handle = 0u;

        _gl.GenTextures(1, &handle);
        _gl.BindTexture(TextureTarget.Texture2DMultisample, handle);
        _gl.TexImage2DMultisample(
            TextureTarget.Texture2DMultisample,
            (uint)sampleCount,
            description.InternalFormat,
            (uint)format.Width,
            (uint)format.Height,
            true);

        _gl.GetTexLevelParameter(
            TextureTarget.Texture2DMultisample,
            0,
            GLEnum.TextureSamples,
            out int actualSamples);

        if (actualSamples != sampleCount)
        {
            var failedHandle = handle;
            _gl.BindTexture(TextureTarget.Texture2DMultisample, 0);
            _gl.DeleteTextures(1, &failedHandle);

            throw new SalixBackendException(SR.MultisampleSampleCountUnavailable(sampleCount, actualSamples));
        }

        return _resources.Add(new OpenGLTextureResource
        {
            Handle = handle,
            Format = format,
            Target = TextureTarget.Texture2DMultisample
        });
    }

}
