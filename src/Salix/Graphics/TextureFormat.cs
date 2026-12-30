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
}
