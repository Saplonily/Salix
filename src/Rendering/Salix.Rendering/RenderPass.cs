using System.Drawing;
using System.Numerics;

namespace Salix.Rendering;

public sealed class RenderPass : IDisposable
{
    private readonly Renderer2D _renderer;
    private readonly RenderFrame _frame;
    private bool _active = true;

    internal RenderPass(Renderer2D renderer, RenderFrame frame, RenderTarget target, long drawList)
    {
        _renderer = renderer;
        _frame = frame;
        Target = target;
        DrawList = drawList;
    }

    internal RenderTarget Target { get; }
    internal long DrawList { get; }

    public Canvas2D CreateCanvas() => CreateCanvas(new Rectangle(0, 0, Target.Width, Target.Height));

    public Canvas2D CreateCanvas(Rectangle viewport)
    {
        RequireActive();
        if (!PixelBounds.FitsInside(viewport, Target.Width, Target.Height))
        {
            throw new ArgumentOutOfRangeException(nameof(viewport), SR.ViewportInvalid);
        }

        return new Canvas2D(this, Matrix3x2.CreateTranslation(viewport.X, viewport.Y), viewport, CanvasMaterial.Default, 1);
    }

    public Canvas2D CreateCanvas(ViewportLayout layout)
    {
        RequireActive();
        if (!PixelBounds.FitsInside(layout.OutputBounds, Target.Width, Target.Height))
        {
            throw new ArgumentOutOfRangeException(nameof(layout), SR.ViewportInvalid);
        }

        return new Canvas2D(this, layout.Transform, layout.ClipBounds, CanvasMaterial.Default, 1);
    }

    internal MaterialSnapshot Capture(CanvasParameters parameters) => _renderer.Snapshots.Capture(parameters, Target);

    internal Texture2D WhiteTexture => _renderer.WhiteTexture;

    internal Span<VertexPositionTextureColor> ReserveQuad(Texture2D texture, CanvasMaterial material, MaterialSnapshot snapshot, Rectangle clip)
        => _renderer.ReserveQuad(this, texture, material, snapshot, clip);

    internal void RequireActive() => ObjectDisposedException.ThrowIf(!_active, this);

    public void Dispose()
    {
        if (!_active)
        {
            return;
        }

        try
        {
            _renderer.Flush(this);
        }
        finally
        {
            try
            {
                _renderer.Device.DrawListEnd();
            }
            finally
            {
                _active = false;
                _renderer.Snapshots.Clear();
                _frame.PassEnded();
            }
        }
    }
}

