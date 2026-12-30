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
        using SalixApplication host = SalixApplicationBuilder.Create()
            .UsePlatform(BackendSession.CreatePlatform())
            .UseGraphics(BackendSession.CreateGraphics(backendName))
            .ConfigureWindow(window =>
            {
                window.Title = "Salix Flappy Bird visual test";
                window.Width = 480;
                window.Height = 720;
                window.StartVisible = false;
            })
            .ConfigureGraphics(graphics => graphics.VerticalSync = VerticalSyncMode.Off)
            .Build();

        ReadyFrame frame = new();
        host.Run(frame);

        Assert.IsNotNull(frame.Image, "The host exited without rendering the Ready frame.");
        ReferenceImage.AssertMatches(backendName, "flappy-bird-ready", frame.Image,
            channelTolerance: 2, allowedDifferenceRatio: 0.005);

        // A missing edge column fits within the full-frame difference budget.
        RenderedImage expected = RenderedImage.Load(ReferenceImage.PathFor("flappy-bird-ready"));
        int last = expected.Width - 1;
        for (int y = 0; y < expected.Height; y++)
        {
            OffscreenDraw.Pixel(frame.Image.Pixels, expected.Width, last, y, expected.GetPixel(last, y), tolerance: 2);
        }
    }

    /// <summary>Drives the game's actual load and draw paths at the start of the Ready state, before any input or updates.</summary>
    private sealed class ReadyFrame : IGameApplication
    {
        private readonly FlappyBirdGame _game = new();

        public RenderedImage? Image { get; private set; }

        public void OnLoad(SalixContext context) => _game.OnLoad(context);
        public void OnFixedUpdate(SalixContext context, in FrameTime frameTime) { }
        public void OnUpdate(SalixContext context, in FrameTime frameTime) { }
        public void OnResize(SalixContext context, int width, int height) => _game.OnResize(context, width, height);
        public void OnUnload(SalixContext context) => _game.OnUnload(context);

        public void OnRender(SalixContext context, in FrameTime frameTime)
        {
            _game.OnRender(context, default);
            Image = BackendSession.Capture(context.RenderingDevice, context.Window);
            context.Exit();
        }
    }
}
