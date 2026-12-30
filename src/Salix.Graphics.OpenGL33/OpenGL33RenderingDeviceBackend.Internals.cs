using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Silk.NET.OpenGL;
using GLUniformType = Silk.NET.OpenGL.UniformType;

namespace Salix.Graphics.OpenGL33;

internal sealed unsafe partial class OpenGL33RenderingDeviceBackend : IRenderingDeviceBackend, IDisposable
{
    private static FramebufferFormat GetFramebufferFormat(ReadOnlySpan<OpenGLTextureResource> textures, FramebufferFormat? formatOverride)
    {
        if (formatOverride is null)
        {
            Span<AttachmentFormat> formats = stackalloc AttachmentFormat[textures.Length];
            for (int index = 0; index < textures.Length; index++)
            {
                OpenGLTextureResource texture = textures[index];
                formats[index] = new AttachmentFormat(texture.Format.Format, (TextureSamples)texture.SampleCount);
            }

            return new FramebufferFormat(formats);
        }

        ReadOnlySpan<AttachmentFormat> declaredFormats = formatOverride.Attachments;
        if (declaredFormats.Length != textures.Length)
        {
            throw new SalixBackendException(
                SR.FramebufferFormatAttachmentCountMismatch(declaredFormats.Length, textures.Length));
        }

        for (int index = 0; index < declaredFormats.Length; index++)
        {
            AttachmentFormat declared = declaredFormats[index];
            OpenGLTextureResource actual = textures[index];

            if (declared.Format != actual.Format.Format)
            {
                throw new SalixBackendException(
                    SR.FramebufferFormatAttachmentMismatch(index, declared.Format, actual.Format.Format));
            }

            int declaredSamples = OpenGLConversions.GetSampleCount(declared.Samples);
            if (declaredSamples != actual.SampleCount)
            {
                throw new SalixBackendException(
                    SR.FramebufferFormatSamplesMismatch(index, declaredSamples, actual.SampleCount));
            }
        }

        return formatOverride;
    }

    private OpenGLTextureResource GetColorAttachment(OpenGLFramebufferResource framebuffer, int colorAttachmentIndex)
    {
        if ((uint)colorAttachmentIndex >= (uint)framebuffer.ColorAttachmentIds.Length)
        {
            throw new SalixBackendException(
                SR.FramebufferColorAttachmentIndexOutOfRange(colorAttachmentIndex, framebuffer.ColorAttachmentIds.Length));
        }

        return Get<OpenGLTextureResource>(framebuffer.ColorAttachmentIds[colorAttachmentIndex]);
    }

    private static int GetFormatSampleCount(ReadOnlySpan<AttachmentFormat> formats)
    {
        int sampleCount = OpenGLConversions.GetSampleCount(formats[0].Samples);

        for (int index = 1; index < formats.Length; index++)
        {
            if (OpenGLConversions.GetSampleCount(formats[index].Samples) != sampleCount)
            {
                throw new SalixBackendException(SR.FramebufferFormatSampleCountMismatch);
            }
        }

        return sampleCount;
    }

    private static bool HasStencilAttachment(ReadOnlySpan<AttachmentFormat> formats)
    {
        foreach (AttachmentFormat attachment in formats)
        {
            if (attachment.Format == DataFormat.Depth24Stencil8)
            {
                return true;
            }
        }

        return false;
    }

    private static ReadBufferMode ToReadBufferMode(int colorAttachmentIndex)
        => (ReadBufferMode)((int)ReadBufferMode.ColorAttachment0 + colorAttachmentIndex);

    private static DrawBufferMode ToDrawBufferMode(int colorAttachmentIndex)
        => (DrawBufferMode)((int)DrawBufferMode.ColorAttachment0 + colorAttachmentIndex);

    private int GetMaximumSamples()
    {
        if (_maximumSamples < 0)
        {
            _maximumSamples = _gl.GetInteger(GLEnum.MaxSamples);
        }

        return _maximumSamples;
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

    /// <summary>OpenGL image origin is bottom-left; the framework exposes images top-row-first.</summary>
    private static void FlipRows(byte[] pixels, int width, int height)
    {
        byte[] row = new byte[width * 4];

        for (int top = 0, bottom = height - 1; top < bottom; top++, bottom--)
        {
            int topOffset = top * width * 4;
            int bottomOffset = bottom * width * 4;

            System.Buffer.BlockCopy(pixels, topOffset, row, 0, row.Length);
            System.Buffer.BlockCopy(pixels, bottomOffset, pixels, topOffset, row.Length);
            System.Buffer.BlockCopy(row, 0, pixels, bottomOffset, row.Length);
        }
    }

}
