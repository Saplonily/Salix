namespace Salix.Rendering;

/// <summary>An owned, single-sampled color render target that can be sampled by later passes.</summary>
public sealed class RenderTarget2D : RenderTarget, IDisposable
{
    private readonly Framebuffer _framebuffer;

    public RenderTarget2D(RenderingDevice device, int width, int height, DataFormat format = DataFormat.R8G8B8A8Srgb)
        : base(device, width, height)
    {
        ArgumentNullException.ThrowIfNull(device);
        if (width <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(width), SR.RenderTargetSizeInvalid);
        }
        if (height <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(height), SR.RenderTargetSizeInvalid);
        }
        if (format is DataFormat.Depth24Stencil8 or DataFormat.Depth32Float)
        {
            throw new ArgumentOutOfRangeException(nameof(format), SR.ColorTargetFormatRequired);
        }

        Color = new Texture2D(device, TextureFormat.ColorAttachment(width, height, format) with
        {
            Usage = TextureUsageBits.ColorAttachment | TextureUsageBits.Sampling
        });
        try
        {
            _framebuffer = new Framebuffer(device, [Color]);
        }
        catch
        {
            Color.Dispose();
            throw;
        }
    }

    /// <summary>The borrowed color attachment, valid until this target is disposed.</summary>
    public Texture2D Color { get; }
    public override FramebufferFormat Format => _framebuffer.Format;

    internal override bool ContainsAttachment(Texture2D texture) => texture == Color;

    internal override long BeginDrawList(RenderPassOptions options)
    {
        ObjectDisposedException.ThrowIf(_framebuffer.IsDisposed, this);
        ObjectDisposedException.ThrowIf(Color.IsDisposed, Color);
        return Device.DrawListBegin(_framebuffer, options.InitialColorAction, options.FinalColorAction,
            InitialAction.Discard, FinalAction.Discard,
            options.PremultipliedClearColor is ClearColor clear ? [clear] : []);
    }

    public void Dispose()
    {
        _framebuffer.Dispose();
        Color.Dispose();
    }
}

