namespace Salix.Tests.Graphics;

public sealed partial class OffscreenStencilTests
{
    private sealed class StencilTarget : IDisposable
    {
        private readonly RenderingDevice _device;
        private readonly Texture2D _color;
        private readonly Texture2D _depthStencil;

        public StencilTarget(RenderingDevice device)
        {
            _device = device;
            _color = OffscreenDraw.Attachment(device, Width, Height);
            _depthStencil = OffscreenDraw.Attachment(device, Width, Height, DataFormat.Depth24Stencil8);
            Framebuffer = new Framebuffer(device, [_color, _depthStencil]);
        }

        public Framebuffer Framebuffer { get; }

        public void Record(Action<long> draw, InitialAction initialDepth = InitialAction.Clear, uint clearStencil = 0)
        {
            long list = OffscreenDraw.Begin(_device, Framebuffer, [OffscreenDraw.Black], initialDepth, clearStencil);
            try
            {
                draw(list);
            }
            finally
            {
                _device.DrawListEnd();
            }
        }

        public void AssertHalves((int, int, int, int) left, (int, int, int, int) right, string? context = null)
        {
            byte[] pixels = Framebuffer.ReadColor();
            OffscreenDraw.Pixel(pixels, Width, 5, 7, left, context: context);
            OffscreenDraw.Pixel(pixels, Width, 18, 7, right, context: context);
        }

        public void Dispose()
        {
            Framebuffer.Dispose();
            _depthStencil.Dispose();
            _color.Dispose();
        }
    }
}
