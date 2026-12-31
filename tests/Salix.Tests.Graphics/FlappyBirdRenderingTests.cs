using Salix.Sample.FlappyBird;

namespace Salix.Tests.Graphics;

[TestClass]
[GraphicsEnvironment]
public sealed class FlappyBirdRenderingTests
{
    [TestMethod]
    [DynamicData(nameof(BackendCases.All), typeof(BackendCases))]
    public void ReadyFrame_MatchesReferenceImage(string backendName)
    {
        var graphics = new CapturingBackend(BackendSession.CreateGraphics(backendName));
        using SalixApplication host = SalixApplicationBuilder.Create()
            .UsePlatform(BackendSession.CreatePlatform())
            .UseGraphics(graphics)
            .ConfigureWindow(window =>
            {
                window.Title = "Salix Flappy Bird visual test";
                window.Width = 480;
                window.Height = 720;
                window.StartVisible = false;
            })
            .ConfigureGraphics(graphics => graphics.VerticalSync = VerticalSyncMode.Off)
            .Build();

        host.Start(new FlappyBirdGame());
        host.Tick(0);

        Assert.IsNotNull(graphics.Image, "The host exited without rendering the Ready frame.");
        ReferenceImage.AssertMatches(backendName, "flappy-bird-ready", graphics.Image,
            channelTolerance: 2, allowedDifferenceRatio: 0.005);

        // A missing edge column fits within the full-frame difference budget.
        RenderedImage expected = RenderedImage.Load(ReferenceImage.PathFor("flappy-bird-ready"));
        int last = expected.Width - 1;
        for (int y = 0; y < expected.Height; y++)
        {
            OffscreenDraw.Pixel(graphics.Image.Pixels, expected.Width, last, y, expected.GetPixel(last, y), tolerance: 2);
        }
    }

    private sealed class CapturingBackend : IGraphicsBackend
    {
        private readonly IGraphicsBackend _inner;
        private IPlatformWindow _window = null!;
        private RenderingDevice _device = null!;

        public CapturingBackend(IGraphicsBackend inner) => _inner = inner;

        public string Name => _inner.Name;
        public RenderedImage? Image { get; private set; }

        public RenderingDevice Initialize(IPlatformWindow window, in GraphicsOptions options)
        {
            _window = window;
            _device = _inner.Initialize(window, options);
            return _device;
        }

        public void ResizeBackbuffer(int width, int height) => _inner.ResizeBackbuffer(width, height);

        public void Present(VerticalSyncMode verticalSync)
        {
            Image = BackendSession.Capture(_device, _window);
            _inner.Present(verticalSync);
        }

        public void Dispose() => _inner.Dispose();
    }
}
