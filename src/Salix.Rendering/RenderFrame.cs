using System.Drawing;
using System.Numerics;

namespace Salix.Rendering;

public sealed class RenderFrame : IDisposable
{
    private readonly Renderer2D _renderer;
    private bool _active = true;
    private RenderPass? _pass;

    internal RenderFrame(Renderer2D renderer, int width, int height)
    {
        _renderer = renderer;
        Width = width;
        Height = height;
        Output = new ScreenRenderTarget(renderer.Device, width, height);
    }

    public int Width { get; }
    public int Height { get; }
    public RenderTarget Output { get; }

    public RenderPass BeginPass(RenderTarget target, ClearColor clearColor)
        => BeginPass(target, RenderPassOptions.Clear(clearColor));

    public RenderPass BeginPass(RenderTarget target, RenderPassOptions options)
    {
        ArgumentNullException.ThrowIfNull(target);
        ObjectDisposedException.ThrowIf(!_active, this);
        if (_pass is not null)
        {
            throw new InvalidOperationException(SR.PassAlreadyActive);
        }

        if (!ReferenceEquals(target.Device, _renderer.Device))
        {
            throw new ArgumentException(SR.TargetFromAnotherDevice, nameof(target));
        }

        if (target is ScreenRenderTarget && target != Output)
        {
            throw new ArgumentException(SR.OutputDoesNotBelongToFrame, nameof(target));
        }

        if ((options.InitialColorAction == InitialAction.Clear && options.ClearColor is null) ||
            options.FinalColorAction is not (FinalAction.Read or FinalAction.Discard))
        {
            throw new ArgumentException(SR.PassOptionsInvalid, nameof(options));
        }

        long drawList = target.BeginDrawList(options);
        try
        {
            target.Device.DrawListSetViewport(drawList, 0, 0, target.Width, target.Height);
            return _pass = new RenderPass(_renderer, this, target, drawList);
        }
        catch
        {
            target.Device.DrawListEnd();
            throw;
        }
    }

    internal void PassEnded() => _pass = null;

    public void Dispose()
    {
        if (!_active)
        {
            return;
        }

        if (_pass is not null)
        {
            throw new InvalidOperationException(SR.EndPassBeforeDisposingFrame);
        }

        _active = false;
        _renderer.EndFrame(this);
    }
}
