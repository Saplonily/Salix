namespace Salix;

/// <summary>Groups borrowed color and depth/stencil attachments.</summary>
public sealed class Framebuffer : GraphicsResource
{
    public Framebuffer(RenderingDevice device, ReadOnlySpan<Texture2D> textures, FramebufferFormat? formatOverride = null)
        : base(device)
    {
        Handle = device.Backend.FramebufferCreate(device.HandlesOf(textures), formatOverride);
        Format = device.Backend.FramebufferGetFormat(Handle);
    }

    public FramebufferFormat Format { get; }

    /// <summary>Reads a single-sampled color attachment as top-row-first RGBA8, retaining its linear or sRGB encoding.</summary>
    public byte[] ReadColor(int colorAttachmentIndex = 0)
        => Device.Backend.FramebufferReadColor(Handle, colorAttachmentIndex);

    /// <summary>Resolves multisampled color to a single-sampled attachment of the same size and format.</summary>
    public void ResolveColorTo(Framebuffer destination, int sourceColorAttachmentIndex = 0, int destinationColorAttachmentIndex = 0)
        => Device.Backend.FramebufferResolveColor(Handle, sourceColorAttachmentIndex,
            Device.HandleOf(destination), destinationColorAttachmentIndex);
}

