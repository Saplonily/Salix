using Silk.NET.Core.Native;
using Silk.NET.Direct3D11;
using DxgiFormat = Silk.NET.DXGI.Format;

namespace Salix.Graphics.DirectX11;

internal sealed unsafe partial class DirectX11RenderingDeviceBackend
{
    private static GraphicsCapabilities GetCapabilities(D3DFeatureLevel level)
    {
        bool level11 = level >= D3DFeatureLevel.Level110;
        return new GraphicsCapabilities(
            shaderFormat: ShaderFormat.Hlsl50,
            maximumTexture2DSize: level11 ? 16384 : 8192,
            maximumTexture3DSize: 2048,
            maximumTextureCubeSize: level11 ? 16384 : 8192,
            maximumTextureArrayLayers: level11 ? 2048 : 512,
            maximumColorAttachments: 8,
            maximumVertexAttributes: level >= D3DFeatureLevel.Level101 ? 32 : 16,
            maximumUniformBufferSize: 65536,
            maximumFragmentTextureUnits: 16,
            maximumAnisotropy: 16,
            supportsWireframe: true,
            supportsDepthClamp: true,
            supportsIndependentBlend: level >= D3DFeatureLevel.Level101,
            supportsClampToBorder: true);
    }

    public TextureSupport GetTextureSupport(in TextureFormat format)
    {
        bool sampling = (format.Usage & TextureUsageBits.Sampling) != 0;
        bool color = (format.Usage & TextureUsageBits.ColorAttachment) != 0;
        bool multisampled = format.Samples > TextureSamples.Samples1;
        if (DirectX11Conversions.IsDepthStencil(format.Format)
            && (sampling || (format.Usage & TextureUsageBits.CanUpdate) != 0)) return default;

        FormatSupport required = format.Type switch
        {
            TextureType.Texture3D => FormatSupport.Texture3D,
            TextureType.TextureCube => FormatSupport.Texturecube,
            _ => FormatSupport.Texture2D
        };
        if (format.Mipmaps > 1) required |= FormatSupport.Mip;
        if (sampling) required |= FormatSupport.ShaderSample;
        if (color) required |= FormatSupport.RenderTarget;
        if (color && multisampled) required |= FormatSupport.MultisampleRendertarget;
        if ((format.Usage & TextureUsageBits.DepthStencilAttachment) != 0) required |= FormatSupport.DepthStencil;
        if ((format.Usage & TextureUsageBits.Storage) != 0) required |= FormatSupport.TypedUnorderedAccessView;

        DxgiFormat native = DirectX11Conversions.ToDxgiFormat(format.Format);
        uint flags;
        SilkMarshal.ThrowHResult(_device->CheckFormatSupport(native, &flags));
        FormatSupport support = (FormatSupport)flags;
        if ((support & required) != required || (multisampled && !SupportsSampleCount(native, (int)format.Samples)))
        {
            return default;
        }

        bool rgba8 = color && DirectX11Conversions.IsColorReadbackFormat(format.Format);
        return new TextureSupport(
            canFilterLinearly: sampling,
            canBlend: color && (support & FormatSupport.Blendable) != 0,
            canReadColor: rgba8 && !multisampled,
            canResolveColor: rgba8 && multisampled && (support & FormatSupport.MultisampleResolve) != 0);
    }

    private bool SupportsSampleCount(DxgiFormat format, int sampleCount)
    {
        uint levels;
        SilkMarshal.ThrowHResult(_device->CheckMultisampleQualityLevels(format, (uint)sampleCount, &levels));
        return levels != 0;
    }
}
