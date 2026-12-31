namespace Salix;

/// <summary>Operations available for a specific texture description. The default value denotes an unsupported description.</summary>
public readonly record struct TextureSupport
{
    /// <summary>Describes a supported texture and the operations allowed by its requested usage.</summary>
    public TextureSupport(bool canFilterLinearly, bool canBlend, bool canReadColor, bool canResolveColor)
    {
        CanCreate = true;
        CanFilterLinearly = canFilterLinearly;
        CanBlend = canBlend;
        CanReadColor = canReadColor;
        CanResolveColor = canResolveColor;
    }

    /// <summary>The descriptor is supported, independently of available memory and initial pixel data.</summary>
    public bool CanCreate { get; }
    public bool CanFilterLinearly { get; }
    public bool CanBlend { get; }

    /// <summary>The texture can be read with <see cref="Framebuffer.ReadColor"/> as a single-sampled color attachment.</summary>
    public bool CanReadColor { get; }

    /// <summary>The texture can be resolved to a single-sampled color attachment of the same size and format.</summary>
    public bool CanResolveColor { get; }
}
