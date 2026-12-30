using Salix;

namespace Salix.Resource;

/// <summary>Specifies how decoded pixels are prepared for upload.</summary>
public enum TextureLoadMode
{
    /// <summary>Convert straight RGBA8 colors to premultiplied alpha in linear space.</summary>
    PremultiplyAlpha,

    /// <summary>Upload the decoded bytes unchanged, for data textures or already premultiplied colors.</summary>
    Preserve
}

