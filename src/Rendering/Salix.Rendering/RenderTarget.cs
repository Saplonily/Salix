namespace Salix.Rendering;

/// <summary>A render destination accepted by a render pass.</summary>
public abstract class RenderTarget
{
    internal RenderTarget(RenderingDevice device, int width, int height)
    {
        Device = device;
        Width = width;
        Height = height;
    }

    internal RenderingDevice Device { get; }
    public int Width { get; }
    public int Height { get; }
    public abstract FramebufferFormat Format { get; }
    internal abstract long BeginDrawList(RenderPassOptions options);
    internal abstract bool ContainsAttachment(Texture2D texture);
}
