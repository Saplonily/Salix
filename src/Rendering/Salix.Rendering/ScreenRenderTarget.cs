namespace Salix.Rendering;

internal sealed class ScreenRenderTarget : RenderTarget
{
    internal ScreenRenderTarget(RenderingDevice device, int width, int height) : base(device, width, height) { }

    public override FramebufferFormat Format => Device.ScreenFormat;
    internal override bool ContainsAttachment(Texture2D texture) => false;

    internal override long BeginDrawList(RenderPassOptions options)
    {
        if (options.InitialColorAction == InitialAction.Discard || options.FinalColorAction != FinalAction.Read)
        {
            throw new ArgumentException(SR.ScreenPassOptionsInvalid, nameof(options));
        }

        return Device.DrawListBeginForScreen(clearColor: options.PremultipliedClearColor);
    }
}

