using System.Runtime.InteropServices;
using System.Text;
using Silk.NET.Core.Native;
using Silk.NET.Direct3D.Compilers;
using Silk.NET.Direct3D11;
using Silk.NET.Maths;
using DxgiFormat = Silk.NET.DXGI.Format;
using DxgiSampleDesc = Silk.NET.DXGI.SampleDesc;

namespace Salix.Graphics.DirectX11;

internal sealed unsafe partial class DirectX11RenderingDeviceBackend : IRenderingDeviceBackend, IDisposable
{
    private static FramebufferFormat GetFramebufferFormat(ReadOnlySpan<DirectX11TextureResource> textures, FramebufferFormat? formatOverride)
    {
        if (formatOverride is null)
        {
            Span<AttachmentFormat> formats = stackalloc AttachmentFormat[textures.Length];
            for (int index = 0; index < textures.Length; index++)
            {
                DirectX11TextureResource texture = textures[index];
                formats[index] = new AttachmentFormat(texture.Format.Format, (TextureSamples)texture.SampleCount);
            }

            return new FramebufferFormat(formats);
        }

        ReadOnlySpan<AttachmentFormat> attachments = formatOverride.Attachments;
        if (attachments.Length != textures.Length)
        {
            throw new SalixBackendException(SR.FramebufferFormatOverrideMismatch);
        }

        for (int index = 0; index < attachments.Length; index++)
        {
            if (attachments[index].Format != textures[index].Format.Format
                || NormalizeSampleCount(attachments[index].Samples) != textures[index].SampleCount)
            {
                throw new SalixBackendException(SR.FramebufferFormatOverrideMismatch);
            }
        }

        return formatOverride;
    }

    private DirectX11TextureResource GetColorAttachment(DirectX11FramebufferResource framebuffer, int colorAttachmentIndex)
    {
        if ((uint)colorAttachmentIndex >= (uint)framebuffer.ColorTextures.Length)
        {
            throw new SalixBackendException(SR.ColorAttachmentIndexOutOfRange(
                colorAttachmentIndex,
                framebuffer.ColorTextures.Length));
        }

        return Get<DirectX11TextureResource>(framebuffer.ColorTextures[colorAttachmentIndex]);
    }

    private static void EnsureSamplable(DirectX11TextureResource texture, ResourceId textureId)
    {
        if (texture.IsMultisampled)
        {
            throw new SalixBackendException(SR.MultisampledTextureCannotBeSampled(textureId));
        }
    }

    private static void ValidateMultisampledTexture(
        in TextureFormat format,
        int sampleCount,
        ReadOnlySpan<byte> initialData)
    {
        if (format.Type != TextureType.Texture2D
            || format.Mipmaps > 1
            || format.ArrayLayers > 1
            || format.Depth > 1)
        {
            throw new SalixBackendException(SR.MultisampledTextureRequirements(sampleCount));
        }

        if (!initialData.IsEmpty)
        {
            throw new SalixBackendException(SR.MultisampledTextureInitialData(sampleCount));
        }

        TextureUsageBits requiredUsage = DirectX11Conversions.IsDepthStencil(format.Format)
            ? TextureUsageBits.DepthStencilAttachment
            : TextureUsageBits.ColorAttachment;

        if (format.Usage != requiredUsage)
        {
            throw new SalixBackendException(SR.MultisampledTextureRequirements(sampleCount));
        }
    }

    /// <summary>Treats the default struct value as one sample; every other value must be a real sample count.</summary>
    private static int NormalizeSampleCount(TextureSamples samples) => (int)samples switch
    {
        0 => 1,
        1 => 1,
        2 => 2,
        4 => 4,
        8 => 8,
        _ => throw new SalixBackendException(SR.UnsupportedSampleCount(samples))
    };

    private static int GetFormatSampleCount(ReadOnlySpan<AttachmentFormat> attachments)
    {
        int sampleCount = NormalizeSampleCount(attachments[0].Samples);

        for (int index = 1; index < attachments.Length; index++)
        {
            if (NormalizeSampleCount(attachments[index].Samples) != sampleCount)
            {
                throw new SalixBackendException(SR.FramebufferFormatSampleCountMismatch);
            }
        }

        return sampleCount;
    }

    private static bool HasStencilAttachment(ReadOnlySpan<AttachmentFormat> attachments)
    {
        foreach (AttachmentFormat attachment in attachments)
        {
            if (DirectX11Conversions.HasStencil(attachment.Format))
            {
                return true;
            }
        }

        return false;
    }

    private static DepthStencilopDesc ToStencilFace(in StencilFaceState face) => new()
    {
        StencilFailOp = DirectX11Conversions.ToStencilOperation(face.FailOperation),
        StencilDepthFailOp = DirectX11Conversions.ToStencilOperation(face.DepthFailOperation),
        StencilPassOp = DirectX11Conversions.ToStencilOperation(face.PassOperation),
        StencilFunc = DirectX11Conversions.ToComparisonFunction(face.CompareOperator)
    };

}
