using System.Drawing;
using System.Numerics;
using Salix.IO;
using Salix.Rendering;
using Salix.Resource;
using StbImageWriteSharp;

namespace Salix.Tests.Graphics;

[TestClass]
[GraphicsEnvironment]
public sealed class Canvas2DRenderingTests
{
    [TestMethod]
    [DynamicData(nameof(BackendCases.All), typeof(BackendCases))]
    public void CanvasShader_CapturesNumericAndTextureValuesBeforeDrawingAndRestoresTheDefaultProgram(string backend)
    {
        using BackendSession session = BackendSession.Start(backend, 64, 64);
        RenderingDevice device = session.Device;
        var source = new EmbeddedResourceBlobSource(typeof(Canvas2DRenderingTests).Assembly, "Content/");
        using ContentManager<string> content = new(config => config.UseCanvasShaders(device, source));
        using Texture2D green = new(device, 1, 1, DataFormat.R8G8B8A8Unorm, [0, 255, 0, 255]);
        using Texture2D redBlue = new(device, 2, 1, DataFormat.R8G8B8A8Unorm, [255, 0, 0, 255, 0, 0, 255, 255]);
        using Texture2D blueRed = new(device, 2, 1, DataFormat.R8G8B8A8Unorm, [0, 0, 255, 255, 255, 0, 0, 255]);
        using RenderTarget2D result = new(device, 9, 1, DataFormat.R8G8B8A8Unorm);
        using Framebuffer readback = new(device, [result.Color]);
        using Renderer2D renderer = new(device);
        CanvasShader shader = content.Load<CanvasShader>("mix");
        CanvasMaterial clamp = CanvasMaterial.Default.WithShader(shader);
        CanvasMaterial repeat = clamp.WithSampler("Overlay", SamplerState.NearestRepeat);
        CanvasParameters parameters = shader.CreateParameters();
        CanvasParameter<float> amount = parameters.Get<float>("Amount");
        parameters.Set("Offset", new Vector2(0.75f, 0));
        parameters.Set("Mode", 1);
        parameters.Set("Tint", new Vector3(1, 0.5f, 1));
        parameters.Set("Opacity", 1f);
        parameters.Set("Gain", new Vector4(1, 1, 0.5f, 1));
        using RenderFrame frame = renderer.BeginFrame(64, 64);
        using (RenderPass pass = frame.BeginPass(result, ClearColor.Transparent))
        {
            Canvas2D canvas = pass.CreateCanvas();
            amount.Value = 0.25f;
            parameters.Set("Overlay", redBlue);
            Canvas2D a = canvas.WithMaterial(repeat, parameters);
            amount.Value = 0.75f;
            parameters.Set("Overlay", blueRed);
            Canvas2D b = canvas.WithMaterial(repeat, parameters);
            Canvas2D c = canvas.WithMaterial(clamp, parameters);
            parameters.Set("Mode", 0);
            a.Sprite(green, Vector2.Zero);
            b.Translated(1, 0).Clipped(new RectangleF(0, 0, 1, 1)).WithOpacity(0.5f).Sprite(green, Vector2.Zero);
            a.Sprite(green, new Vector2(2, 0));
            a.Sprite(green, new Vector2(3, 0), material: CanvasMaterial.Default);
            c.Sprite(green, new Vector2(4, 0));
            a.Rectangle(new(5, 0, 4, 1), new(0, 1, 0, 1));
            a.Rectangle(new(6, 0, 1, 1), new(0, 1, 0, 1), material: CanvasMaterial.Default);
        }

        byte[] pixels = readback.ReadColor();
        OffscreenDraw.Pixel(pixels, result.Width, 0, 0, (64, 96, 0, 255), 1);
        OffscreenDraw.Pixel(pixels, result.Width, 1, 0, (0, 16, 96, 223), 1);
        OffscreenDraw.Pixel(pixels, result.Width, 2, 0, (64, 96, 0, 255), 1);
        OffscreenDraw.Pixel(pixels, result.Width, 3, 0, (0, 255, 0, 255));
        OffscreenDraw.Pixel(pixels, result.Width, 4, 0, (191, 32, 0, 255), 1);
        OffscreenDraw.Pixel(pixels, result.Width, 5, 0, (64, 96, 0, 255), 1);
        OffscreenDraw.Pixel(pixels, result.Width, 6, 0, (0, 255, 0, 255));
        OffscreenDraw.Pixel(pixels, result.Width, 8, 0, (64, 96, 0, 255), 1);
    }

    [TestMethod]
    [DynamicData(nameof(BackendCases.All), typeof(BackendCases))]
    public void SkytrailGlow_ComposesCollectableBloomWithoutChangingUnboundDrawing(string backend)
    {
        using BackendSession session = BackendSession.Start(backend, 64, 64);
        RenderingDevice device = session.Device;
        var source = new EmbeddedResourceBlobSource(typeof(Canvas2DRenderingTests).Assembly, "Content/");
        using CanvasShader shader = new CanvasShaderLoader(device).Load("glow.canvasshader", source);
        using Texture2D white = new(device, 1, 1, DataFormat.R8G8B8A8Unorm, [255, 255, 255, 255]);
        using RenderTarget2D world = new(device, 1, 1);
        using RenderTarget2D bloom = new(device, 1, 1, DataFormat.R32G32B32A32Float);
        using RenderTarget2D result = new(device, 4, 1, DataFormat.R8G8B8A8Unorm);
        using Framebuffer readback = new(device, [result.Color]);
        using Renderer2D renderer = new(device);
        CanvasMaterial glow = CanvasMaterial.Default.WithShader(shader).WithSampler("Bloom", SamplerState.LinearClamp);
        CanvasParameters parameters = shader.CreateParameters();
        parameters.Set("Bloom", bloom.Color);
        parameters.Set("Vignette", 0f);
        parameters.Set("Pulse", 0f);
        using RenderFrame frame = renderer.BeginFrame(64, 64);
        using (frame.BeginPass(world, OffscreenDraw.Black)) { }
        using (RenderPass sourcePass = frame.BeginPass(bloom, ClearColor.Transparent))
        {
            sourcePass.CreateCanvas().Sprite(white, Vector2.Zero);
        }
        using (RenderPass pass = frame.BeginPass(result, ClearColor.Transparent))
        {
            Canvas2D canvas = pass.CreateCanvas();
            for (int i = 0; i < 3; i++)
            {
                parameters.Set("BloomStrength", i * 0.3f);
                canvas.WithMaterial(glow, parameters).Sprite(world.Color, new Vector2(i, 0));
            }
            canvas.Sprite(world.Color, new Vector2(3, 0));
        }
        byte[] pixels = readback.ReadColor();
        OffscreenDraw.Pixel(pixels, 4, 0, 0, (0, 0, 0, 255));
        for (int channel = 0; channel < 3; channel++)
        {
            Assert.IsTrue(pixels[4 + channel] > 0 && pixels[8 + channel] > pixels[4 + channel]);
        }
        OffscreenDraw.Pixel(pixels, 4, 3, 0, (0, 0, 0, 255));
    }

    [TestMethod]
    [DynamicData(nameof(BackendCases.All), typeof(BackendCases))]
    public void CanvasShader_LinksCustomVertexAndFragmentEntryPointsWithoutParameters(string backend)
    {
        using BackendSession session = BackendSession.Start(backend, 64, 64);
        RenderingDevice device = session.Device;
        var source = new EmbeddedResourceBlobSource(typeof(Canvas2DRenderingTests).Assembly, "Content/");
        using CanvasShader shader = new CanvasShaderLoader(device).Load("swizzle.canvasshader", source);
        using Texture2D white = new(device, 1, 1, DataFormat.R8G8B8A8Unorm, [255, 255, 255, 255]);
        using RenderTarget2D result = new(device, 2, 1, DataFormat.R8G8B8A8Unorm);
        using Framebuffer readback = new(device, [result.Color]);
        using Renderer2D renderer = new(device);
        using RenderFrame frame = renderer.BeginFrame(64, 64);
        using (RenderPass pass = frame.BeginPass(result, ClearColor.Transparent))
        {
            Canvas2D canvas = pass.CreateCanvas();
            Vector4 red = new(1, 0, 0, 1);
            canvas.WithMaterial(CanvasMaterial.Default.WithShader(shader)).Sprite(white, Vector2.Zero, Vector2.One, red);
            canvas.Sprite(white, Vector2.UnitX, Vector2.One, red);
        }
        byte[] pixels = readback.ReadColor();
        OffscreenDraw.Pixel(pixels, 2, 0, 0, (0, 0, 255, 255));
        OffscreenDraw.Pixel(pixels, 2, 1, 0, (255, 0, 0, 255));
    }

    [TestMethod]
    [DynamicData(nameof(BackendCases.All), typeof(BackendCases))]
    public void Shapes_UseLocalStrokeWidthsAndCoverTranslucentCornersOnlyOnce(string backend)
    {
        using BackendSession session = BackendSession.Start(backend, 64, 64);
        RenderingDevice device = session.Device;
        using RenderTarget2D target = new(device, 32, 16, DataFormat.R8G8B8A8Unorm);
        using Framebuffer readback = new(device, [target.Color]);
        using Renderer2D renderer = new(device);
        using RenderFrame frame = renderer.BeginFrame(64, 64);
        using (RenderPass pass = frame.BeginPass(target, ClearColor.Transparent))
        {
            Canvas2D canvas = pass.CreateCanvas();
            canvas.WithOpacity(0.5f).RectangleOutline(new(12, 12, -12, -12), new(1, 0, 0, 0.5f), 3);
            canvas.RectangleOutline(new(4, 4, 4, 4), Vector4.One, 2);
            canvas.Clipped(new(12, 0, 14, 12)).Scaled(new Vector2(2, 3))
                .Line(new(8, 2), new(15, 2), new(0, 0, 1, 1), 2);
            canvas.Rectangle(new Vector2(32, 6), new Vector2(-4, -6), new(1, 0, 0, 1));
            canvas.Quad(new(12, 12), new(18, 16), new(24, 12), new(18, 8), new(0, 1, 0, 1));
            canvas.Triangle(new(24, 16), new(24, 10), new(32, 16), new(1, 0, 0, 1));
        }

        byte[] pixels = readback.ReadColor();
        for (int y = 0; y < 12; y++)
        for (int x = 0; x < 12; x++)
        {
            bool border = x < 3 || y < 3 || x >= 9 || y >= 9;
            bool center = x >= 4 && y >= 4 && x < 8 && y < 8;
            OffscreenDraw.Pixel(pixels, 32, x, y, border ? (64, 0, 0, 64) : center ? (255, 255, 255, 255) : default, 1);
        }
        OffscreenDraw.Pixel(pixels, 32, 15, 5, default);
        OffscreenDraw.Pixel(pixels, 32, 16, 3, (0, 0, 255, 255));
        OffscreenDraw.Pixel(pixels, 32, 25, 8, (0, 0, 255, 255));
        OffscreenDraw.Pixel(pixels, 32, 25, 9, default);
        OffscreenDraw.Pixel(pixels, 32, 26, 5, default);
        OffscreenDraw.Pixel(pixels, 32, 29, 2, (255, 0, 0, 255));
        OffscreenDraw.Pixel(pixels, 32, 18, 10, (0, 255, 0, 255));
        OffscreenDraw.Pixel(pixels, 32, 18, 14, (0, 255, 0, 255));
        OffscreenDraw.Pixel(pixels, 32, 25, 14, (255, 0, 0, 255));
        OffscreenDraw.Pixel(pixels, 32, 31, 10, default);
    }

    [TestMethod]
    [DynamicData(nameof(BackendCases.All), typeof(BackendCases))]
    public void Draw_PreservesOrderAcrossTexturesAndLargeRuns(string backend)
    {
        using BackendSession session = BackendSession.Start(backend, 160, 160);
        RenderingDevice device = session.Device;
        using Texture2D red = new(device, 1, 1, DataFormat.R8G8B8A8Unorm, [255, 0, 0, 255]);
        using Texture2D green = new(device, 1, 1, DataFormat.R8G8B8A8Unorm, [0, 255, 0, 255]);
        using Renderer2D renderer = new(device);

        RenderedImage image = session.RenderAndCapture((d, width, height) =>
        {
            using RenderFrame frame = renderer.BeginFrame(width, height);
            using RenderPass pass = frame.BeginPass(frame.Output, new ClearColor(0, 0, 0, 1));
            Canvas2D canvas = pass.CreateCanvas().Scaled(new Vector2(width / 160f, height / 160f));
            canvas.Sprite(red, new Vector2(12, 12), new Vector2(90, 112), Vector4.One);
            canvas.Sprite(green, new Vector2(42, 12), new Vector2(90, 112), Vector4.One);
            for (int i = 0; i < 128 * 32; i++)
            {
                canvas.Sprite(red, new Vector2(16 + i % 128, 128 + i / 128));
            }
            canvas.Sprite(red, new Vector2(72, 12), new Vector2(32, 112), Vector4.One);
        });

        Verify(24, 255, 0, "first red sprite");
        Verify(56, 0, 255, "green over red");
        Verify(88, 255, 0, "last red over green after a large run");
        Verify(120, 0, 255, "green outside red sprites");
        for (int y = 128; y < 160; y++)
        {
            PixelAssert.Matches(image, image.Width / 2, y * image.Height / 160, 255, 0, 0, "each row of the large run");
        }

        void Verify(int x, int expectedRed, int expectedGreen, string description)
            => PixelAssert.Matches(image, x * image.Width / 160, image.Height / 2, expectedRed, expectedGreen, 0, description);
    }

    [TestMethod]
    [DynamicData(nameof(BackendCases.All), typeof(BackendCases))]
    public void Draw_ComposedSceneMatchesReference(string backend)
    {
        using BackendSession session = BackendSession.Start(backend, 256, 192);
        RenderingDevice device = session.Device;
        using Texture2D quadrants = new(device, 2, 2, DataFormat.R8G8B8A8Unorm,
        [
            255, 0, 0, 255, 0, 255, 0, 255,
            0, 0, 255, 255, 255, 255, 0, 255
        ]);
        using Texture2D red = new(device, 1, 1, DataFormat.R8G8B8A8Unorm, [255, 0, 0, 255]);
        using Renderer2D renderer = new(device);
        CanvasMaterial repeat = new(new SamplerState(
            MagnificationFilter: SamplerFilter.Nearest, MinificationFilter: SamplerFilter.Nearest, RepeatU: SamplerRepeatMode.Repeat),
            CanvasMaterial.Default.Blend);

        RenderedImage image = session.RenderAndCapture((d, width, height) =>
        {
            using RenderFrame frame = renderer.BeginFrame(width, height);
            using RenderPass pass = frame.BeginPass(frame.Output, new ClearColor(0, 0, 0, 1));
            Canvas2D canvas = pass.CreateCanvas().Scaled(new Vector2(width / 256f, height / 192f));
            canvas.Sprite(quadrants, new Vector2(16, 80), new Vector2(64, -64), Vector4.One,
                rotation: MathF.PI / 2, pivot: new Vector2(48, 48));
            canvas.Sprite(red, new Vector2(104, 16), new Vector2(64), Vector4.One);
            canvas.Sprite(quadrants, new Vector2(120, 24), new Vector2(32, 48), new Vector4(1, 1, 1, 0.5f),
                source: new TextureAtlasRegion(1, 0, 1, 2));
            canvas.Sprite(quadrants, new Vector2(16, 104), new Vector2(192, 48), Vector4.One,
                new Vector2(-1, 0), new Vector2(2, 1), material: repeat);
        });

        ReferenceImage.AssertMatches(backend, "canvas-sprites", image, channelTolerance: 2, allowedDifferenceRatio: 0);
    }

    [TestMethod]
    [DynamicData(nameof(BackendCases.All), typeof(BackendCases))]
    public void DrawUv_UsesSamplerRepeatOutsideTheTexture(string backend)
    {
        using BackendSession session = BackendSession.Start(backend, 160, 160);
        RenderingDevice device = session.Device;
        using Texture2D texture = new(device, 2, 1, DataFormat.R8G8B8A8Unorm,
            [255, 0, 0, 255, 0, 255, 0, 255]);
        using Renderer2D renderer = new(device);
        CanvasMaterial repeat = new(new SamplerState(
            MagnificationFilter: SamplerFilter.Nearest, MinificationFilter: SamplerFilter.Nearest, RepeatU: SamplerRepeatMode.Repeat),
            CanvasMaterial.Default.Blend);

        RenderedImage image = session.RenderAndCapture((d, width, height) =>
        {
            Vector2 size = new(width, height);
            using RenderFrame frame = renderer.BeginFrame(width, height);
            using RenderPass pass = frame.BeginPass(frame.Output, RenderPassOptions.Load);
            pass.CreateCanvas().Scaled(new Vector2(width / 160f, height / 160f))
                .Sprite(texture, Vector2.Zero, size, Vector4.One, new Vector2(-1, 0), Vector2.One, material: repeat);
        });

        for (int column = 0; column < 4; column++)
        {
            bool red = (column & 1) == 0;
            PixelAssert.Matches(image, (2 * column + 1) * image.Width / 8, image.Height / 2,
                red ? 255 : 0, red ? 0 : 255, 0, $"repeated texture column {column}");
        }
    }

    [TestMethod]
    [DynamicData(nameof(BackendCases.RgbaFormats), typeof(BackendCases))]
    public void RenderTarget_TransparentLayerMatchesDirectDrawingAndAcceptsGroupTintAndOpacity(string backend, DataFormat format)
    {
        using BackendSession session = BackendSession.Start(backend, 64, 64);
        RenderingDevice device = session.Device;
        using Texture2D halfRed = new(device, 1, 1, DataFormat.R8G8B8A8Unorm, [128, 0, 0, 128]);
        using Texture2D white = new(device, 1, 1, DataFormat.R8G8B8A8Unorm, [255, 255, 255, 255]);
        using RenderTarget2D layer = new(device, 4, 1, format);
        using RenderTarget2D result = new(device, 4, 3, DataFormat.R8G8B8A8Unorm);
        using Framebuffer readback = new(device, [result.Color]);
        using Renderer2D renderer = new(device);
        using RenderFrame frame = renderer.BeginFrame(session.Window.ClientWidth, session.Window.ClientHeight);
        using (RenderPass pass = frame.BeginPass(layer, ClearColor.Transparent))
        {
            DrawPair(pass.CreateCanvas());
        }
        using (RenderPass pass = frame.BeginPass(result, RenderPassOptions.Clear(new ClearColor(0, 0, 1, 0.5f))))
        {
            DrawPair(pass.CreateCanvas());
        }
        using (RenderPass pass = frame.BeginPass(result, RenderPassOptions.Load))
        {
            Canvas2D canvas = pass.CreateCanvas();
            canvas.Sprite(layer.Color, new Vector2(0, 1));
            canvas.WithOpacity(0.5f).WithOpacity(0.5f).Sprite(layer.Color, new Vector2(0, 2), new Vector2(4, 1),
                new Vector4(0.5f, 1, 1, 0.5f));
        }

        byte[] pixels = readback.ReadColor();
        for (int y = 0; y < 2; y++)
        {
            OffscreenDraw.Pixel(pixels, 4, 0, y, (128, 0, 64, 192), tolerance: 1);
            OffscreenDraw.Pixel(pixels, 4, 1, y, (64, 128, 32, 224), tolerance: 1);
            OffscreenDraw.Pixel(pixels, 4, 2, y, (0, 128, 64, 192), tolerance: 1);
            OffscreenDraw.Pixel(pixels, 4, 3, y, (0, 0, 128, 128), tolerance: 1);
        }
        // The group scales the composited overlap by 1/8, then halves only the red channel.
        OffscreenDraw.Pixel(pixels, 4, 0, 2, (8, 0, 120, 136), tolerance: 1);
        OffscreenDraw.Pixel(pixels, 4, 1, 2, (4, 16, 116, 140), tolerance: 1);
        OffscreenDraw.Pixel(pixels, 4, 2, 2, (0, 16, 120, 136), tolerance: 1);
        OffscreenDraw.Pixel(pixels, 4, 3, 2, (0, 0, 128, 128), tolerance: 1);

        void DrawPair(Canvas2D canvas)
        {
            canvas.Sprite(halfRed, Vector2.Zero, new Vector2(2, 1), Vector4.One);
            canvas.Sprite(white, new Vector2(1, 0), new Vector2(2, 1), new Vector4(0, 1, 0, 0.5f));
        }
    }

    [TestMethod]
    [DynamicData(nameof(BackendCases.All), typeof(BackendCases))]
    public void LinearFiltering_DoesNotBleedColorFromTransparentPngTexels(string backend)
    {
        using BackendSession session = BackendSession.Start(backend, 64, 64);
        RenderingDevice device = session.Device;
        using MemoryStream png = new();
        byte[] texels = [255, 0, 0, 255, 0, 255, 0, 0];
        new ImageWriter().WritePng(texels, 2, 1, ColorComponents.RedGreenBlueAlpha, png);
        MemoryBlobSource<string> assets = new();
        assets.Add("edge.png", png.ToArray());
        Texture2DLoader loader = new(device, new PngImageDecoder());
        using Texture2D edge = loader.Load("edge.png", assets);
        using RenderTarget2D result = new(device, 6, 2, DataFormat.R8G8B8A8Unorm);
        using Framebuffer readback = new(device, [result.Color]);
        using Renderer2D renderer = new(device);
        using RenderFrame frame = renderer.BeginFrame(session.Window.ClientWidth, session.Window.ClientHeight);
        using (RenderPass pass = frame.BeginPass(result, new ClearColor(0, 0, 1, 1)))
        {
            CanvasMaterial linear = new(SamplerState.LinearClamp, CanvasMaterial.Default.Blend);
            Canvas2D canvas = pass.CreateCanvas();
            canvas.Sprite(edge, Vector2.Zero, new Vector2(6, 1), Vector4.One, material: linear);
            canvas.Sprite(edge, new Vector2(0, 1), new Vector2(6, 1), Vector4.One);
        }

        byte[] pixels = readback.ReadColor();
        OffscreenDraw.Pixel(pixels, 6, 2, 0, (170, 0, 85, 255), tolerance: 1);
        OffscreenDraw.Pixel(pixels, 6, 3, 0, (85, 0, 170, 255), tolerance: 1);
        OffscreenDraw.Pixel(pixels, 6, 2, 1, (255, 0, 0, 255));
        OffscreenDraw.Pixel(pixels, 6, 3, 1, (0, 0, 255, 255));
    }

    [TestMethod]
    [DynamicData(nameof(BackendCases.All), typeof(BackendCases))]
    public void Layout_FitPreservesBarsAndCoverCropsWithinItsOwnRegion(string backend)
    {
        using BackendSession session = BackendSession.Start(backend, 64, 64);
        RenderingDevice device = session.Device;
        using Texture2D white = new(device, 1, 1, DataFormat.R8G8B8A8Unorm, [255, 255, 255, 255]);
        using RenderTarget2D result = new(device, 16, 8, DataFormat.R8G8B8A8Unorm);
        using Framebuffer readback = new(device, [result.Color]);
        using Renderer2D renderer = new(device);
        using RenderFrame frame = renderer.BeginFrame(session.Window.ClientWidth, session.Window.ClientHeight);
        using (RenderPass pass = frame.BeginPass(result, OffscreenDraw.Black))
        {
            Canvas2D left = pass.CreateCanvas(ViewportLayout.Fit(2, 4, new Rectangle(0, 0, 8, 8)));
            Canvas2D right = pass.CreateCanvas(ViewportLayout.Cover(4, 2, new Rectangle(8, 0, 8, 8)));
            left.Sprite(white, new Vector2(-1, 0), new Vector2(4, 4), new Vector4(1, 0, 0, 1));
            right.Sprite(white, Vector2.Zero, new Vector2(2, 2), new Vector4(0, 1, 0, 1));
        }

        byte[] pixels = readback.ReadColor();
        for (int x = 0; x < result.Width; x++)
        {
            var expected = x switch
            {
                >= 2 and < 6 => (255, 0, 0, 255),
                >= 8 and < 12 => (0, 255, 0, 255),
                _ => (0, 0, 0, 255)
            };
            OffscreenDraw.Pixel(pixels, result.Width, x, 4, expected);
        }
    }

    [TestMethod]
    [DynamicData(nameof(BackendCases.All), typeof(BackendCases))]
    public void Draw_InterleavedRegionsKeepTheirOwnOriginsClipsAndSubmissionOrder(string backend)
    {
        using BackendSession session = BackendSession.Start(backend, 64, 64);
        RenderingDevice device = session.Device;
        using Texture2D white = new(device, 1, 1, DataFormat.R8G8B8A8Unorm, [255, 255, 255, 255]);
        using RenderTarget2D result = new(device, 16, 12, DataFormat.R8G8B8A8Unorm);
        using Framebuffer readback = new(device, [result.Color]);
        using Renderer2D renderer = new(device);
        using RenderFrame frame = renderer.BeginFrame(session.Window.ClientWidth, session.Window.ClientHeight);
        using (RenderPass pass = frame.BeginPass(result, OffscreenDraw.Black))
        {
            Canvas2D root = pass.CreateCanvas();
            Canvas2D left = pass.CreateCanvas(new Rectangle(2, 1, 8, 8)).Translated(1, 1)
                .Clipped(new RectangleF(1.5f, 0.5f, 8, 5)).Translated(-2, -1);
            Canvas2D right = pass.CreateCanvas(new Rectangle(6, 4, 8, 6));
            Vector2 size = new(16, 12);
            left.Sprite(white, Vector2.Zero, size, new Vector4(1, 0, 0, 1));
            right.Sprite(white, Vector2.Zero, size, new Vector4(0, 1, 0, 1));
            left.Sprite(white, new Vector2(6, 4), size, new Vector4(0, 0, 1, 1));
            left.Clipped(new RectangleF(10, 0, 5, 8)).Sprite(white, Vector2.Zero, size, Vector4.One);
            root.Sprite(white, new Vector2(0, 11), new Vector2(16, 1), Vector4.One);
        }

        byte[] pixels = readback.ReadColor();
        for (int y = 0; y < result.Height; y++)
        {
            for (int x = 0; x < result.Width; x++)
            {
                var expected = (x, y) switch
                {
                    (_, 11) => (255, 255, 255, 255),
                    ( >= 7 and < 10, >= 5 and < 7) => (0, 0, 255, 255),
                    ( >= 6 and < 14, >= 4 and < 10) => (0, 255, 0, 255),
                    ( >= 4 and < 10, >= 2 and < 7) => (255, 0, 0, 255),
                    _ => (0, 0, 0, 255)
                };
                OffscreenDraw.Pixel(pixels, result.Width, x, y, expected);
            }
        }
    }

    [TestMethod]
    [DynamicData(nameof(BackendCases.All), typeof(BackendCases))]
    public void RenderTarget_PreservesTopRowAndCanBeSampledByFollowingPass(string backend)
    {
        using BackendSession session = BackendSession.Start(backend, 128, 128);
        RenderingDevice device = session.Device;
        using Renderer2D renderer = new(device);
        using RenderTarget2D target = new(device, 64, 64, DataFormat.R8G8B8A8Unorm);
        using Texture2D red = new(device, 1, 1, DataFormat.R8G8B8A8Unorm, [255, 0, 0, 255]);
        using Texture2D blue = new(device, 1, 1, DataFormat.R8G8B8A8Unorm, [0, 0, 255, 255]);

        RenderedImage image = session.RenderAndCapture((_, width, height) =>
        {
            using RenderFrame frame = renderer.BeginFrame(width, height);
            using (RenderPass world = frame.BeginPass(target, new ClearColor(0, 0, 0, 1)))
            {
                Canvas2D canvas = world.CreateCanvas();
                canvas.Sprite(red, Vector2.Zero, new Vector2(64, 32), Vector4.One);
                canvas.Sprite(blue, new Vector2(0, 32), new Vector2(64, 32), Vector4.One);
            }

            using RenderPass output = frame.BeginPass(frame.Output, new ClearColor(0, 0, 0, 1));
            output.CreateCanvas().Sprite(target.Color, Vector2.Zero, new Vector2(width, height), Vector4.One);
        });

        PixelAssert.Matches(image, image.Width / 2, image.Height / 4, 255, 0, 0, "top half of offscreen image");
        PixelAssert.Matches(image, image.Width / 2, image.Height * 3 / 4, 0, 0, 255, "bottom half of offscreen image");
    }
}
