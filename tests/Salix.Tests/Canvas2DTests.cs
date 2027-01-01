using System.Drawing;
using System.Numerics;
using System.Runtime.InteropServices;
using Salix.IO;
using Salix.Rendering;
using Salix.Resource;

namespace Salix.Tests;

[TestClass]
public sealed class Canvas2DTests
{
    [TestMethod]
    public void DefaultCanvas_RejectsDrawingWithoutAnOwningPass()
    {
        Canvas2D canvas = default;
        using Texture2D texture = new(new RenderingDevice(new FakeRenderingDeviceBackend()), 1, 1);

        Assert.ThrowsExactly<InvalidOperationException>(() => canvas.Sprite(texture, Vector2.Zero));
        Assert.ThrowsExactly<InvalidOperationException>(() => canvas.Line(Vector2.Zero, Vector2.Zero, Vector4.One));
    }

    [TestMethod]
    public void CanvasTransform_ComposesLocalOperationsBeforeParentTransform()
    {
        FakeRenderingDeviceBackend backend = new();
        using Renderer2D renderer = new(new RenderingDevice(backend));
        using RenderFrame frame = renderer.BeginFrame(128, 128);
        using RenderPass pass = frame.BeginPass(frame.Output, ClearColor.Transparent);
        Canvas2D canvas = pass.CreateCanvas().Translated(100, 50).Rotated(MathF.PI / 2).Scaled(2);

        Assert.AreEqual(new Vector2(100, 52), Vector2.Transform(new Vector2(1, 0), canvas.Transform));
        Assert.AreEqual(new Vector2(120, 70), Vector2.Transform(new Vector2(10, 10),
            pass.CreateCanvas().Translated(100, 50).Scaled(2).Transform));
    }

    [TestMethod]
    public void CanvasTransform_RejectsNonFiniteValuesWhenDerivingCanvas()
    {
        using Renderer2D renderer = new(new RenderingDevice(new FakeRenderingDeviceBackend()));
        using RenderFrame frame = renderer.BeginFrame(64, 64);
        using RenderPass pass = frame.BeginPass(frame.Output, ClearColor.Transparent);
        Canvas2D canvas = pass.CreateCanvas();

        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => canvas.Translated(0, float.NaN));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => canvas.Rotated(float.PositiveInfinity));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => canvas.Scaled(new Vector2(float.NegativeInfinity, 1)));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => canvas.Transformed(new Matrix3x2(1, 0, float.NaN, 1, 0, 0)));
    }

    [TestMethod]
    public void CanvasTransform_RejectsCompositionOverflowButAllowsZeroScale()
    {
        using Renderer2D renderer = new(new RenderingDevice(new FakeRenderingDeviceBackend()));
        using RenderFrame frame = renderer.BeginFrame(64, 64);
        using RenderPass pass = frame.BeginPass(frame.Output, ClearColor.Transparent);
        Canvas2D canvas = pass.CreateCanvas().Translated(10, 20).Scaled(2);

        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => canvas.Scaled(float.MaxValue));
        Assert.AreEqual(new Vector2(10, 20), Vector2.Transform(Vector2.One, canvas.Scaled(0).Transform));
    }

    [TestMethod]
    public void Fit_MapsFractionalOriginsAndTestsTheDrawablePixelsOnly()
    {
        ViewportLayout layout = ViewportLayout.Fit(4, 2, new Rectangle(10, 20, 10, 8));
        Assert.AreEqual(new Vector2(10, 21.5f), layout.ToTarget(Vector2.Zero));
        Assert.AreEqual(new Rectangle(10, 21, 10, 5), layout.ClipBounds);
        Assert.IsTrue(layout.TryToLogical(new Vector2(10, 21.5f), out Vector2 origin));
        Assert.AreEqual(Vector2.Zero, origin);
        Assert.IsFalse(layout.TryToLogical(new Vector2(15, 20), out _));
        Assert.IsFalse(layout.TryToLogical(new Vector2(15, 26), out _));
        Assert.IsFalse(layout.TryToLogical(new Vector2(20, 22), out _));
        Assert.AreEqual(new Vector2(2, -1), layout.ToLogical(new Vector2(15, 19)));
    }

    [TestMethod]
    public void IntegerFit_AlignsToPixelsAndUsesFractionalFitWhenDownscaling()
    {
        ViewportLayout enlarged = ViewportLayout.IntegerFit(320, 180, 1367, 769);
        Assert.AreEqual(new Rectangle(43, 24, 1280, 720), enlarged.ClipBounds);
        Assert.AreEqual(new Vector2(47, 28), enlarged.ToTarget(Vector2.One));

        ViewportLayout reduced = ViewportLayout.IntegerFit(320, 180, 160, 101);
        Assert.AreEqual(new Vector2(0, 5.5f), reduced.ToTarget(Vector2.Zero));
        Assert.AreEqual(new Vector2(160, 95.5f), reduced.ToTarget(new Vector2(320, 180)));
    }

    [TestMethod]
    public void CoverAndStretch_DifferInWhichLogicalPointsReachTheOutputEdges()
    {
        Rectangle area = new(20, 40, 120, 60);
        ViewportLayout cover = ViewportLayout.Cover(60, 60, area);
        ViewportLayout stretch = ViewportLayout.Stretch(60, 60, area);
        Assert.AreEqual(new Vector2(20, 10), cover.ToTarget(Vector2.Zero));
        Assert.IsFalse(cover.TryToLogical(new Vector2(20, 10), out _));
        Assert.IsTrue(cover.TryToLogical(new Vector2(20, 40), out Vector2 topLeft));
        Assert.AreEqual(new Vector2(0, 15), topLeft);
        Assert.AreEqual(new Vector2(20, 40), stretch.ToTarget(Vector2.Zero));
        Assert.AreEqual(new Vector2(60, 60), stretch.ToLogical(new Vector2(140, 100)));
    }

    [TestMethod]
    public void InverseTransform_MapsPointsAndMotionWithoutClippingOrTranslatingDeltas()
    {
        ViewportLayout layout = ViewportLayout.Stretch(60, 30, new Rectangle(20, 40, 120, 120));
        Vector2 outside = new(-2, 36);
        Assert.AreEqual(outside, Vector2.Transform(layout.ToTarget(outside), layout.InverseTransform));
        Assert.AreEqual(new Vector2(3, 2), Vector2.TransformNormal(new Vector2(6, 8), layout.InverseTransform));
        Assert.ThrowsExactly<InvalidOperationException>(() => _ = default(ViewportLayout).InverseTransform);
    }

    [TestMethod]
    public void Layout_RejectsInvalidDimensionsAndOutOfTargetOutputEvenWhenContentFits()
    {
        Assert.ThrowsExactly<InvalidOperationException>(() => default(ViewportLayout).ToLogical(Vector2.Zero));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => ViewportLayout.IntegerFit(0, 1, 10, 10));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => ViewportLayout.Fit(1, 1, 10, 0));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() =>
            ViewportLayout.Cover(1, 1, new Rectangle(int.MaxValue, 0, 1, 1)));

        using Renderer2D renderer = new(new RenderingDevice(new FakeRenderingDeviceBackend()));
        using RenderFrame frame = renderer.BeginFrame(100, 80);
        using RenderPass pass = frame.BeginPass(frame.Output, ClearColor.Transparent);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => pass.CreateCanvas(default(ViewportLayout)));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => pass.CreateCanvas(ViewportLayout.Fit(1, 1, 120, 80)));
    }

    [TestMethod]
    public void Sprite_PreservesSubmissionOrderAndBatchesCompatibleNeighbors()
    {
        FakeRenderingDeviceBackend backend = new();
        RenderingDevice device = new(backend);
        using Texture2D first = new(device, 1, 1);
        using Texture2D second = new(device, 1, 1);
        using Renderer2D renderer = new(device);
        using (RenderFrame frame = renderer.BeginFrame(128, 128))
        using (RenderPass pass = frame.BeginPass(frame.Output, ClearColor.Transparent))
        {
            Canvas2D canvas = pass.CreateCanvas();
            canvas.Sprite(first, Vector2.Zero);
            canvas.Sprite(first, Vector2.One);
            canvas.Sprite(second, Vector2.Zero);
            Assert.AreEqual(12u, backend.LastIndexedDraw!.Value.IndexCount);
            Assert.AreEqual(8 * VertexPositionTextureColor.Stride, backend.LastBufferUpdate!.Value.Data.Length);
            canvas.Sprite(first, new Vector2(2));
        }

        Assert.AreEqual(3, backend.DrawListCalls.Count(call => call == "DrawIndexed"));
        Assert.AreEqual(6u, backend.LastIndexedDraw!.Value.IndexCount);
        Assert.AreEqual(4 * VertexPositionTextureColor.Stride,
            backend.LastBufferUpdate!.Value.Data.Length);
    }

    [TestMethod]
    public void Shapes_BatchAcrossKindsBetweenSpritesAndReleaseTheirTextureWithTheRenderer()
    {
        FakeRenderingDeviceBackend backend = new();
        RenderingDevice device = new(backend);
        using Texture2D sprite = new(device, 1, 1);
        ResourceId shapeTexture;
        using (Renderer2D renderer = new(device))
        using (RenderFrame frame = renderer.BeginFrame(32, 32))
        {
            using (RenderPass pass = frame.BeginPass(frame.Output, ClearColor.Transparent))
            {
                Canvas2D canvas = pass.CreateCanvas();
                canvas.Sprite(sprite, Vector2.Zero);
                canvas.Rectangle(new(0, 0, 12, 12), Vector4.One);
                canvas.Line(new(1, 3), new(8, 6), new(1, 0, 0, 1), 2);
                canvas.WithOpacity(0.5f).Triangle(new(0, 0), new(6, 0), new(0, 6), Vector4.One);
                canvas.Quad(new(1, 1), new(9, 1), new(8, 8), new(2, 8), Vector4.One);
                canvas.RectangleOutline(new(0, 0, 12, 12), Vector4.One);
                canvas.Sprite(sprite, Vector2.One);
                shapeTexture = backend.LastUniformSet!.Value.Uniforms[0].ResourceId;
            }

            Assert.AreEqual(3, backend.DrawListCalls.Count(call => call == "DrawIndexed"));
            Assert.IsFalse(backend.FreedResources.Contains(shapeTexture));
        }
        Assert.IsTrue(backend.FreedResources.Contains(shapeTexture));
        Assert.IsFalse(sprite.IsDisposed);
    }

    [TestMethod]
    public void Shapes_SkipEmptyGeometryButRejectInvalidStrokesAndUnorderedQuads()
    {
        FakeRenderingDeviceBackend backend = new();
        using Renderer2D renderer = new(new RenderingDevice(backend));
        using RenderFrame frame = renderer.BeginFrame(16, 16);
        Canvas2D canvas;
        using (RenderPass pass = frame.BeginPass(frame.Output, ClearColor.Transparent))
        {
            canvas = pass.CreateCanvas();
            canvas.Line(Vector2.Zero, Vector2.Zero, Vector4.One);
            canvas.Line(Vector2.Zero, Vector2.One, Vector4.One, 0);
            canvas.Rectangle(Vector2.Zero, new Vector2(0, 8), Vector4.One);
            canvas.RectangleOutline(new(0, 0, 8, 8), Vector4.One, 0);
            canvas.Triangle(Vector2.Zero, Vector2.One, new(2, 2), Vector4.One);
            canvas.Quad(Vector2.Zero, Vector2.One, new(2, 2), new(3, 3), Vector4.One);
            canvas.Clipped(new(20, 20, 1, 1)).Rectangle(new(0, 0, 8, 8), Vector4.One);

            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => canvas.Line(Vector2.Zero, Vector2.One, Vector4.One, -1));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => canvas.RectangleOutline(new(0, 0, 8, 8), Vector4.One, float.NaN));
            Assert.ThrowsExactly<ArgumentException>(() => canvas.Quad(new(0, 0), new(5, 5), new(0, 5), new(5, 0), Vector4.One));
            Assert.ThrowsExactly<ArgumentException>(() => canvas.Quad(new(0, 0), new(5, 0), new(1, 1), new(0, 5), Vector4.One));
        }

        Assert.IsNull(backend.LastIndexedDraw);
        Assert.ThrowsExactly<ObjectDisposedException>(() => canvas.Rectangle(default, Vector4.One));
    }

    [TestMethod]
    public void CircleAndRing_DrawInOrderAndRejectInvalidDimensionsOrProgress()
    {
        FakeRenderingDeviceBackend backend = new();
        using Renderer2D renderer = new(new RenderingDevice(backend));
        using RenderFrame frame = renderer.BeginFrame(32, 32);
        using (RenderPass pass = frame.BeginPass(frame.Output, ClearColor.Transparent))
        {
            Canvas2D canvas = pass.CreateCanvas();
            canvas.Circle(new(8, 8), 4, Vector4.One);
            canvas.Ring(new(16, 16), 8, 2, Vector4.One, 0.5f);
            canvas.Ring(new(16, 16), new Vector2(8, 4), 2, Vector4.One);
            canvas.Circle(new(4, 4), 3, 12, Vector4.One);
            canvas.Ring(new(16, 16), 8, 2, 20, Vector4.One, 0.5f);
            canvas.Circle(Vector2.Zero, 0, Vector4.One);
            canvas.Ring(Vector2.Zero, 8, 2, Vector4.One, 0);

            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => canvas.Circle(Vector2.Zero, -1, Vector4.One));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => canvas.Ring(Vector2.Zero, 8, -1, Vector4.One));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => canvas.Circle(Vector2.Zero, 8, 2, Vector4.One));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => canvas.Ring(Vector2.Zero, new Vector2(8), 2, 2, Vector4.One));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => canvas.Ring(Vector2.Zero, 8, 2, Vector4.One, float.NaN));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => canvas.Ring(Vector2.Zero, 8, 2, Vector4.One, 1.1f));
        }

        Assert.AreEqual(1, backend.DrawListCalls.Count(call => call == "DrawIndexed"));
        Assert.AreEqual(142u * 6u, backend.LastIndexedDraw!.Value.IndexCount);
    }

    [TestMethod]
    public void ClippedCanvas_UsesTargetSpaceScissorAndCannotDrawAfterPassEnds()
    {
        FakeRenderingDeviceBackend backend = new();
        RenderingDevice device = new(backend);
        using Texture2D texture = new(device, 1, 1);
        using Renderer2D renderer = new(device);
        Canvas2D expired;
        using (RenderFrame frame = renderer.BeginFrame(100, 80))
        {
            using (RenderPass pass = frame.BeginPass(frame.Output, ClearColor.Transparent))
            {
                expired = pass.CreateCanvas(new Rectangle(20, 10, 40, 30)).Scaled(2)
                    .Clipped(new RectangleF(0, 0, 10, 8));
                expired.Sprite(texture, Vector2.Zero);
            }

            Assert.ThrowsExactly<ObjectDisposedException>(() => expired.Sprite(texture, Vector2.Zero));
        }

        Assert.AreEqual((20, 10, 20, 16), (backend.LastScissor!.Value.X, backend.LastScissor.Value.Y,
            backend.LastScissor.Value.Width, backend.LastScissor.Value.Height));
    }

    [TestMethod]
    public void ClippedCanvas_AcceptsQuarterTurnsAndMirrorsButNotObliqueClips()
    {
        FakeRenderingDeviceBackend backend = new();
        RenderingDevice device = new(backend);
        using Texture2D image = new(device, 1, 1);
        using Renderer2D renderer = new(device);
        using RenderFrame frame = renderer.BeginFrame(64, 64);
        using (RenderPass pass = frame.BeginPass(frame.Output, ClearColor.Transparent))
        {
            Canvas2D root = pass.CreateCanvas().Translated(20, 30);
            RectangleF bounds = new(2, 4, 6, 8);
            Assert.ThrowsExactly<ArgumentException>(() => root.Rotated(0.1f).Clipped(bounds));
            root.Rotated(MathF.PI / 2).Scaled(new Vector2(-1, 1)).Clipped(bounds)
                .Sprite(image, Vector2.Zero);
        }
        var clip = backend.LastScissor!.Value;
        Assert.AreEqual((8, 22, 8, 6), (clip.X, clip.Y, clip.Width, clip.Height));
    }

    [TestMethod]
    public void Sprite_UsesFullTransformInSubmittedVertices()
    {
        FakeRenderingDeviceBackend backend = new();
        RenderingDevice device = new(backend);
        using Texture2D texture = new(device, 8, 4);
        using Renderer2D renderer = new(device);
        using (RenderFrame frame = renderer.BeginFrame(128, 64))
        using (RenderPass pass = frame.BeginPass(frame.Output, ClearColor.Transparent))
        {
            pass.CreateCanvas().Translated(32, 16).Scaled(2).Sprite(texture, Vector2.Zero,
                new Vector2(8, 4), new Vector4(1, 0.5f, 0.25f, 0.75f),
                source: new TextureAtlasRegion(2, 1, 4, 2));
        }

        VertexPositionTextureColor[] vertices = MemoryMarshal.Cast<byte, VertexPositionTextureColor>(
            backend.LastBufferUpdate!.Value.Data.AsSpan()).ToArray();
        Assert.AreEqual(new Vector2(-0.5f, 0.5f), vertices[0].Position);
        Assert.AreEqual(new Vector2(-0.25f, 0.5f), vertices[1].Position);
        Assert.AreEqual(new Vector2(0.25f, 0.25f), vertices[0].TextureCoordinate);
        Assert.AreEqual(new Vector2(0.75f, 0.75f), vertices[2].TextureCoordinate);
        Assert.AreEqual(new Vector4(0.75f, 0.375f, 0.1875f, 0.75f), vertices[0].Color);
    }

    [TestMethod]
    public void TextureRegion_ResolvesNamesAndKeepsNestedCropsInsideTheirParent()
    {
        RenderingDevice device = new(new FakeRenderingDeviceBackend());
        using TextureAtlas atlas = new(new Texture2D(device, 32, 16), new()
        {
            ["tile"] = new TextureAtlasRegion(8, 2, 12, 8)
        });

        Assert.IsFalse(atlas.TryGetTextureRegion("absent", out _));
        Assert.ThrowsExactly<KeyNotFoundException>(() => atlas.GetTextureRegion("absent"));
        Assert.IsTrue(atlas.TryGetTextureRegion("tile", out TextureRegion tile));
        TextureRegion crop = tile.Subregion(3, 1, 6, 5).Subregion(new TextureAtlasRegion(2, 3, 4, 2));
        Assert.AreSame(atlas.Texture, crop.Texture);
        Assert.AreEqual(new TextureAtlasRegion(13, 6, 4, 2), crop.Source);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => crop.Subregion(1, 0, 4, 2));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => tile.Subregion(-1, 0, 2, 2));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => tile.Subregion(0, 0, 2, 0));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => tile.Subregion(int.MaxValue, 0, 1, 1));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() =>
            new TextureRegion(atlas.Texture, new TextureAtlasRegion(30, 0, 3, 1)));
    }

    [TestMethod]
    public void TextureRegion_DrawsAtNativeSizeAndBatchesWithEquivalentNamedSprites()
    {
        FakeRenderingDeviceBackend backend = new();
        RenderingDevice device = new(backend);
        using TextureAtlas atlas = new(new Texture2D(device, 16, 8), new()
        {
            ["tile"] = new TextureAtlasRegion(4, 2, 8, 4)
        });
        TextureRegion tile = atlas.GetTextureRegion("tile");
        using Renderer2D renderer = new(device);
        using (RenderFrame frame = renderer.BeginFrame(32, 32))
        using (RenderPass pass = frame.BeginPass(frame.Output, ClearColor.Transparent))
        {
            Canvas2D canvas = pass.CreateCanvas();
            canvas.Sprite(tile, Vector2.Zero);
            Vector2 size = new(-6, 12);
            Vector4 tint = new(1, 0.5f, 0, 0.5f);
            canvas.Sprite(tile, Vector2.One, size, tint, 0.75f, Vector2.Zero);
            canvas.Sprite(atlas, "tile", Vector2.One, size, tint, 0.75f, Vector2.Zero);
        }

        Assert.AreEqual(1, backend.DrawListCalls.Count(call => call == "DrawIndexed"));
        var vertices = MemoryMarshal.Cast<byte, VertexPositionTextureColor>(backend.LastBufferUpdate!.Value.Data.AsSpan());
        Assert.AreEqual(new Vector2(-0.5f, 0.75f), vertices[2].Position);
        Assert.AreEqual(new Vector2(0.25f, 0.25f), vertices[0].TextureCoordinate);
        Assert.AreEqual(new Vector2(0.75f, 0.75f), vertices[2].TextureCoordinate);
        for (int i = 4; i < 8; i++)
        {
            Assert.AreEqual(vertices[i], vertices[i + 4]);
        }
    }

    [TestMethod]
    public void TextureRegion_RequiresALiveTextureOnTheDrawingDevice()
    {
        RenderingDevice device = new(new FakeRenderingDeviceBackend());
        using Renderer2D renderer = new(device);
        using RenderFrame frame = renderer.BeginFrame(32, 32);
        using RenderPass pass = frame.BeginPass(frame.Output, ClearColor.Transparent);
        Canvas2D canvas = pass.CreateCanvas();
        using Texture2D foreign = new(new RenderingDevice(new FakeRenderingDeviceBackend()), 4, 4);
        Assert.ThrowsExactly<ArgumentException>(() => canvas.Sprite(new TextureRegion(foreign), Vector2.Zero));
        Assert.ThrowsExactly<InvalidOperationException>(() => canvas.Sprite(default(TextureRegion), Vector2.Zero));

        TextureRegion borrowed;
        using (TextureAtlas atlas = new(new Texture2D(device, 4, 4), new() { ["icon"] = new(0, 0, 3, 2) }))
        {
            borrowed = atlas.GetTextureRegion("icon").Subregion(1, 0, 2, 2);
        }

        Assert.ThrowsExactly<ObjectDisposedException>(() => canvas.Sprite(borrowed, Vector2.Zero));
    }

    [TestMethod]
    public void CanvasOpacityAndMaterial_AffectOnlyTheirDerivedDrawingState()
    {
        FakeRenderingDeviceBackend backend = new();
        RenderingDevice device = new(backend);
        using Texture2D texture = new(device, 1, 1);
        using Renderer2D renderer = new(device);
        CanvasMaterial opaque = new(CanvasMaterial.Default.Sampler, new PipelineColorBlendAttachment(EnableBlend: false));

        using (RenderFrame frame = renderer.BeginFrame(32, 32))
        using (RenderPass pass = frame.BeginPass(frame.Output, ClearColor.Transparent))
        {
            Canvas2D canvas = pass.CreateCanvas();
            canvas.WithOpacity(0.5f).WithMaterial(opaque).Sprite(texture, Vector2.Zero,
                Vector2.One, new Vector4(1, 1, 1, 0.8f));
            canvas.Sprite(texture, Vector2.One, Vector2.One, new Vector4(1, 1, 1, 0.8f));
        }

        Assert.IsTrue(backend.LastRenderPipeline!.ColorBlend.Attachments[0].EnableBlend);
        VertexPositionTextureColor[] vertices = MemoryMarshal.Cast<byte, VertexPositionTextureColor>(
            backend.LastBufferUpdate!.Value.Data.AsSpan()).ToArray();
        Assert.AreEqual(0.8f, vertices[0].Color.W, 0.00001f);
    }

    [TestMethod]
    public void CanvasShader_CreatesIndependentParameterSetsAndBorrowsTextures()
    {
        RenderingDevice device = new(new FakeRenderingDeviceBackend());
        using Texture2D overlay = new(device, 1, 1);
        var source = new EmbeddedResourceBlobSource(typeof(Canvas2DTests).Assembly, "Content/");
        using ContentManager<string> content = new(config => config.UseRendering2D(device, source));
        CanvasShader shader = content.Load<CanvasShader>("mix");
        CanvasParameters first = shader.CreateParameters();
        CanvasParameters second = shader.CreateParameters();
        CanvasParameter<float> amount = first.Get<float>("Amount");
        first.Set("Amount", 0.25f);
        Assert.AreEqual(0.25f, amount.Value);
        amount.Value = 0.75f;
        Assert.AreEqual(0.75f, first.Get<float>("Amount").Value);
        Assert.AreEqual(0f, second.Get<float>("Amount").Value);
        first.Set("Tint", new Vector3(1, 2, 3));
        first.Set("Opacity", 0.5f);
        Assert.AreEqual(new Vector3(1, 2, 3), first.Get<Vector3>("Tint").Value);
        first.Set("Overlay", overlay);
        Assert.AreSame(overlay, first.Get<Texture2D>("Overlay").Value);
        Assert.ThrowsExactly<ArgumentException>(() => first.Get<float>("amount"));
        Assert.ThrowsExactly<ArgumentException>(() => first.Set("Mode", 1f));
        CanvasMaterial material = CanvasMaterial.Default.WithShader(shader);
        Assert.ThrowsExactly<ArgumentException>(() => material.WithSampler("Tint", SamplerState.LinearClamp));
        Assert.AreEqual(material, material.WithSampler("Overlay", SamplerState.LinearRepeat).WithSampler("Overlay", SamplerState.NearestClamp));
        content.Unload("mix");
        Assert.IsTrue(shader.IsDisposed);
        Assert.ThrowsExactly<ObjectDisposedException>(() => shader.CreateParameters());
        Assert.IsFalse(overlay.IsDisposed);
    }

    [TestMethod]
    public void WithMaterial_RejectsMissingOrIncompatibleParametersAndAttachmentFeedback()
    {
        RenderingDevice device = new(new FakeRenderingDeviceBackend());
        RenderingDevice other = new(new FakeRenderingDeviceBackend());
        var source = new EmbeddedResourceBlobSource(typeof(Canvas2DTests).Assembly, "Content/");
        using CanvasShader shader = new CanvasShaderLoader(device).Load("mix.canvasshader", source);
        using CanvasShader different = new CanvasShaderLoader(device).Load("mix.canvasshader", source);
        using CanvasShader foreign = new CanvasShaderLoader(other).Load("swizzle.canvasshader", source);
        using Texture2D texture = new(other, 1, 1);
        using Renderer2D renderer = new(device);
        using RenderTarget2D target = new(device, 8, 8);
        CanvasMaterial material = CanvasMaterial.Default.WithShader(shader);
        CanvasParameters parameters = shader.CreateParameters();
        using RenderFrame frame = renderer.BeginFrame(8, 8);
        using RenderPass pass = frame.BeginPass(target, ClearColor.Transparent);
        Canvas2D canvas = pass.CreateCanvas();
        Assert.ThrowsExactly<ArgumentException>(() => canvas.WithMaterial(material));
        Assert.ThrowsExactly<ArgumentException>(() => canvas.WithMaterial(material.WithShader(different), parameters));
        Assert.ThrowsExactly<ArgumentException>(() => canvas.WithMaterial(material.WithShader(foreign)));
        Assert.ThrowsExactly<ArgumentException>(() => parameters.Set("Overlay", texture));
        Assert.ThrowsExactly<InvalidOperationException>(() => canvas.WithMaterial(material, parameters));
        parameters.Set("Overlay", target.Color);
        Assert.ThrowsExactly<ArgumentException>(() => canvas.WithMaterial(material, parameters));
        pass.Dispose();
        Assert.ThrowsExactly<ObjectDisposedException>(() => canvas.WithMaterial(material, parameters));
        using RenderPass output = frame.BeginPass(frame.Output, ClearColor.Transparent);
        output.CreateCanvas().WithMaterial(material, parameters).Sprite(target.Color, Vector2.Zero);
    }

    [TestMethod]
    public void ShaderSnapshots_BatchUnchangedValuesAndReleaseFailedPassState()
    {
        FakeRenderingDeviceBackend backend = new();
        RenderingDevice device = new(backend);
        var source = new EmbeddedResourceBlobSource(typeof(Canvas2DTests).Assembly, "Content/");
        using CanvasShader shader = new CanvasShaderLoader(device).Load("mix.canvasshader", source);
        using Renderer2D renderer = new(device);
        using Texture2D texture = new(device, 1, 1);
        using Texture2D overlay = new(device, 1, 1);
        CanvasMaterial material = CanvasMaterial.Default.WithShader(shader);
        CanvasParameters parameters = shader.CreateParameters();
        parameters.Set("Overlay", overlay);
        using RenderFrame frame = renderer.BeginFrame(8, 8);
        RenderPass pass = frame.BeginPass(frame.Output, ClearColor.Transparent);
        Canvas2D canvas = pass.CreateCanvas();
        Canvas2D first = canvas.WithMaterial(material, parameters);
        first.Sprite(texture, Vector2.Zero);
        canvas.WithMaterial(material, parameters).Sprite(texture, Vector2.One);
        parameters.Set("Amount", 1f);
        canvas.WithMaterial(material, parameters).Sprite(texture, Vector2.Zero);
        Assert.AreEqual(12u, backend.LastIndexedDraw!.Value.IndexCount);
        overlay.Dispose();
        Assert.ThrowsExactly<ObjectDisposedException>(() => canvas.WithMaterial(material, parameters));
        parameters.Set("Overlay", texture);
        Assert.ThrowsExactly<ObjectDisposedException>(pass.Dispose);
        using (RenderPass next = frame.BeginPass(frame.Output, RenderPassOptions.Load))
        {
            next.CreateCanvas().WithMaterial(material, parameters).Sprite(texture, Vector2.Zero);
        }
        Assert.AreEqual(2, backend.DrawListCalls.Count(call => call == "DrawIndexed"));
    }

    [TestMethod]
    public void RenderTargetOwnsSampleableAttachmentAndCannotReusePreviousFrameOutput()
    {
        FakeRenderingDeviceBackend backend = new();
        RenderingDevice device = new(backend);
        using Renderer2D renderer = new(device);
        using RenderTarget2D target = new(device, 16, 8, DataFormat.R8G8B8A8Unorm);
        using RenderFrame first = renderer.BeginFrame(32, 32);
        RenderTarget staleOutput = first.Output;
        first.Dispose();

        using RenderFrame next = renderer.BeginFrame(32, 32);
        Assert.ThrowsExactly<ArgumentException>(() => next.BeginPass(staleOutput, ClearColor.Transparent));
        Assert.AreEqual(TextureUsageBits.ColorAttachment | TextureUsageBits.Sampling, backend.LastTexture!.Value.Format.Usage);
        Assert.AreEqual(target.Width, target.Color.Width);
    }

    [TestMethod]
    public void CanvasRejectsSamplingTheColorAttachmentBeingWritten()
    {
        FakeRenderingDeviceBackend backend = new();
        RenderingDevice device = new(backend);
        using Renderer2D renderer = new(device);
        using RenderTarget2D target = new(device, 16, 16);
        using RenderFrame frame = renderer.BeginFrame(32, 32);
        using RenderPass pass = frame.BeginPass(target, ClearColor.Transparent);

        Assert.ThrowsExactly<ArgumentException>(() => pass.CreateCanvas().Sprite(target.Color, Vector2.Zero));
    }

    [TestMethod]
    public void Pass_RejectsImplicitAndUnsupportedActionsBeforeRecording()
    {
        FakeRenderingDeviceBackend backend = new();
        RenderingDevice device = new(backend);
        using Renderer2D renderer = new(device);
        using RenderTarget2D target = new(device, 16, 16);
        using RenderFrame frame = renderer.BeginFrame(32, 32);
        Assert.ThrowsExactly<ArgumentException>(() => frame.BeginPass(target, default(RenderPassOptions)));
        Assert.ThrowsExactly<ArgumentException>(() => frame.BeginPass(frame.Output, RenderPassOptions.DontCare));
        RenderPassOptions discard = RenderPassOptions.Load with { FinalColorAction = FinalAction.Discard };
        Assert.ThrowsExactly<ArgumentException>(() => frame.BeginPass(frame.Output, discard));
        Assert.IsNull(backend.LastScreenDrawList);
        Assert.IsNull(backend.LastOffscreenDrawList);

        using (frame.BeginPass(target, discard))
        {
            Assert.AreEqual(InitialAction.Keep, backend.LastOffscreenDrawList!.Value.InitialColor);
            Assert.AreEqual(FinalAction.Discard, backend.LastOffscreenDrawList.Value.FinalColor);
        }
        using (frame.BeginPass(frame.Output, RenderPassOptions.Load))
        {
            Assert.IsNull(backend.LastScreenDrawList!.Value.ClearColor);
        }
        using (frame.BeginPass(frame.Output, new ClearColor(1, 0.5f, 0, 0.5f)))
        {
            Assert.AreEqual(new ClearColor(0.5f, 0.25f, 0, 0.5f), backend.LastScreenDrawList!.Value.ClearColor);
        }
    }

    [TestMethod]
    public void FailedSubmission_InvalidatesCanvasAndDoesNotReplayOnTheNextPass()
    {
        FakeRenderingDeviceBackend backend = new();
        RenderingDevice device = new(backend);
        using Renderer2D renderer = new(device);
        using Texture2D expired = new(device, 1, 1);
        using Texture2D live = new(device, 1, 1);
        using RenderFrame frame = renderer.BeginFrame(32, 32);
        RenderPass first = frame.BeginPass(frame.Output, ClearColor.Transparent);
        Canvas2D old = first.CreateCanvas();
        old.Sprite(expired, Vector2.Zero);
        expired.Dispose();
        Assert.ThrowsExactly<ObjectDisposedException>(first.Dispose);
        Assert.AreEqual("End", backend.DrawListCalls.Last());

        using (RenderPass next = frame.BeginPass(frame.Output, RenderPassOptions.Load))
        {
            Assert.ThrowsExactly<ObjectDisposedException>(() => old.Sprite(live, Vector2.Zero));
            next.CreateCanvas().Sprite(live, Vector2.Zero);
        }
        Assert.AreEqual(6u, backend.LastIndexedDraw!.Value.IndexCount);
        Assert.AreEqual(1, backend.DrawListCalls.Count(call => call == "DrawIndexed"));
    }

    [TestMethod]
    public void Renderer_BorrowsTargetsAndTexturesAndReusesEquivalentOutputFormats()
    {
        FakeRenderingDeviceBackend backend = new();
        RenderingDevice device = new(backend);
        using Texture2D image = new(device, 1, 1);
        using RenderTarget2D target = new(device, 16, 16);
        using (Renderer2D renderer = new(device))
        using (RenderFrame frame = renderer.BeginFrame(32, 32))
        {
            using (RenderPass pass = frame.BeginPass(target, ClearColor.Transparent))
            {
                pass.CreateCanvas().Sprite(image, Vector2.Zero);
            }
            ResourceId pipeline = backend.LastBoundPipeline!.Value.Resource;
            using RenderTarget2D other = new(device, 32, 32);
            using (RenderPass pass = frame.BeginPass(other, RenderPassOptions.DontCare))
            {
                pass.CreateCanvas().Sprite(target.Color, Vector2.Zero);
            }
            Assert.AreEqual(pipeline, backend.LastBoundPipeline!.Value.Resource);
        }
        Assert.IsFalse(image.IsDisposed);
        Assert.IsFalse(target.Color.IsDisposed);
        target.Dispose();
        Assert.IsTrue(target.Color.IsDisposed);
    }
}
