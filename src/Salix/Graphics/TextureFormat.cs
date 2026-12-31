using System.Numerics;

namespace Salix;

/// <summary>Complete description of a texture.</summary>
public readonly record struct TextureFormat(
    DataFormat Format,
    int Width,
    int Height,
    int Depth = 1,
    int ArrayLayers = 1,
    int Mipmaps = 1,
    TextureType Type = TextureType.Texture2D,
    TextureSamples Samples = TextureSamples.Samples1,
    TextureUsageBits Usage = TextureUsageBits.Sampling | TextureUsageBits.CanUpdate
)
{
    public static TextureFormat ColorAttachment(int width, int height, DataFormat format = DataFormat.R8G8B8A8Srgb,
        TextureSamples samples = TextureSamples.Samples1)
        => new(format, width, height, Samples: samples, Usage: TextureUsageBits.ColorAttachment);

    public static TextureFormat DepthStencil(int width, int height, DataFormat format = DataFormat.Depth24Stencil8,
        TextureSamples samples = TextureSamples.Samples1)
        => new(format, width, height, Samples: samples, Usage: TextureUsageBits.DepthStencilAttachment);

    internal bool IsValidFor(GraphicsCapabilities limits)
    {
        const TextureUsageBits attachments = TextureUsageBits.ColorAttachment | TextureUsageBits.DepthStencilAttachment;
        const TextureUsageBits knownUsage = attachments | TextureUsageBits.Sampling | TextureUsageBits.CanUpdate
            | TextureUsageBits.Storage | TextureUsageBits.CanCopyFrom | TextureUsageBits.CanCopyTo;
        if (!Enum.IsDefined(Format) || (Usage & ~knownUsage) != 0 || Width <= 0 || Height <= 0 || Depth <= 0 || ArrayLayers <= 0)
        {
            return false;
        }

        int extent = Math.Max(Width, Math.Max(Height, Depth));
        if (Mipmaps < 1 || Mipmaps > BitOperations.Log2((uint)extent) + 1)
        {
            return false;
        }

        bool dimensionsSupported = Type switch
        {
            TextureType.Texture2D => Depth == 1 && ArrayLayers == 1 && extent <= limits.MaximumTexture2DSize,
            TextureType.Texture2DArray => Depth == 1 && ArrayLayers <= limits.MaximumTextureArrayLayers && extent <= limits.MaximumTexture2DSize,
            TextureType.TextureCube => Depth == 1 && ArrayLayers == 1 && Width == Height && extent <= limits.MaximumTextureCubeSize,
            TextureType.Texture3D => ArrayLayers == 1 && extent <= limits.MaximumTexture3DSize,
            _ => false
        };
        if (!dimensionsSupported) return false;

        TextureUsageBits attachment = Format is DataFormat.Depth24Stencil8 or DataFormat.Depth32Float
            ? TextureUsageBits.DepthStencilAttachment : TextureUsageBits.ColorAttachment;
        if ((Usage & attachments) != 0 && (Type != TextureType.Texture2D || (Usage & attachments) != attachment))
        {
            return false;
        }

        return Samples switch
        {
            0 or TextureSamples.Samples1 => true,
            TextureSamples.Samples2 or TextureSamples.Samples4 or TextureSamples.Samples8 => Mipmaps == 1 && Usage == attachment,
            _ => false
        };
    }
}
