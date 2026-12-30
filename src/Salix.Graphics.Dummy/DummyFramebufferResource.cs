namespace Salix.Graphics.Dummy;

internal sealed class DummyFramebufferResource : DummyResource
{
    public required FramebufferFormat Format;
    public int Width;
    public int Height;

    /// <summary>Color attachment resource ids in color-index order; depth and stencil attachments are not included.</summary>
    public ResourceId[] ColorAttachmentIds = [];
}

