namespace Salix;

/// <summary>Texture usage flags.</summary>
[Flags]
public enum TextureUsageBits : uint
{
    None = 0,
    Sampling = 1 << 0,
    ColorAttachment = 1 << 1,
    DepthStencilAttachment = 1 << 2,
    Storage = 1 << 3,
    CanUpdate = 1 << 4,
    CanCopyFrom = 1 << 5,
    CanCopyTo = 1 << 6
}

