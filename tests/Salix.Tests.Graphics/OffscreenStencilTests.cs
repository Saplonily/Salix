namespace Salix.Tests.Graphics;

[TestClass]
[GraphicsEnvironment]
public sealed partial class OffscreenStencilTests
{
    private const int Width = 24;
    private const int Height = 16;
    private static readonly (int, int, int, int) Black = (0, 0, 0, 255);
    private static readonly (int, int, int, int) White = (255, 255, 255, 255);

    [TestMethod]
    [DynamicData(nameof(BackendCases.All), typeof(BackendCases))]
    public void StencilReference_SurvivesPipelineChangesButStartsAtZeroInEachList(string backend)
    {
        using BackendSession session = BackendSession.Start(backend, 64, 64);
        RenderingDevice device = session.Device;
        using StencilTarget target = new(device);
        using OffscreenDraw geometry = new(device);
        using OffscreenDraw redGeometry = new(device, new ShaderSource("float4 main() : SV_Target { return float4(1, 0, 0, 1); }"));
        RenderPipeline replace = redGeometry.Pipeline(target.Framebuffer, Stencil(new(CompareOperator.Always, PassOperation: StencilOperation.Replace)));
        RenderPipeline equal = geometry.Pipeline(target.Framebuffer, Stencil(new(CompareOperator.Equal), writeMask: 0));
        VertexArray left = redGeometry.Rectangle(-1, 0, -1, 1);
        VertexArray full = geometry.Rectangle(-1, 1, -1, 1);

        target.Record(list =>
        {
            device.DrawListSetStencilReference(list, 7);
            redGeometry.Draw(list, replace, left, Width, Height);
            geometry.Draw(list, equal, full, Width, Height);
        });
        target.AssertHalves(White, Black);

        // Preserve the stencil contents but clear color so only the new list's comparison is visible.
        target.Record(list => geometry.Draw(list, equal, full, Width, Height), initialDepth: InitialAction.Keep);
        target.AssertHalves(Black, White);

        // A zero pipeline stencil write mask must not restrict the next render pass's stencil clear.
        target.Record(list =>
        {
            geometry.Draw(list, equal, full, Width, Height);
            device.DrawListSetStencilReference(list, 0x7E);
            device.DrawListDraw(list);
        }, clearStencil: 0x7E);
        target.AssertHalves(White, White);
    }

    [TestMethod]
    [DynamicData(nameof(BackendCases.All), typeof(BackendCases))]
    public void StencilWriteMask_PreservesUnselectedBitsAndReadMaskIgnoresThem(string backend)
    {
        using BackendSession session = BackendSession.Start(backend, 64, 64);
        RenderingDevice device = session.Device;
        using StencilTarget target = new(device);
        using OffscreenDraw geometry = new(device);
        VertexArray left = geometry.Rectangle(-1, 0, -1, 1);
        VertexArray full = geometry.Rectangle(-1, 1, -1, 1);
        RenderPipeline replaceLow = geometry.Pipeline(target.Framebuffer,
            Stencil(new(CompareOperator.Always, PassOperation: StencilOperation.Replace), writeMask: 0x0F));
        RenderPipeline exact = geometry.Pipeline(target.Framebuffer, Stencil(new(CompareOperator.Equal)));
        RenderPipeline masked = geometry.Pipeline(target.Framebuffer, Stencil(new(CompareOperator.Equal), readMask: 0x0F));

        target.Record(list =>
        {
            device.DrawListSetStencilReference(list, 0x35);
            geometry.Draw(list, replaceLow, left, Width, Height);
        }, clearStencil: 0xA0);
        target.Record(list =>
        {
            device.DrawListSetStencilReference(list, 0xA5);
            geometry.Draw(list, exact, full, Width, Height);
        }, initialDepth: InitialAction.Keep);
        target.AssertHalves(White, Black);

        target.Record(list =>
        {
            device.DrawListSetStencilReference(list, 0xF5);
            geometry.Draw(list, masked, full, Width, Height);
        }, initialDepth: InitialAction.Keep);
        target.AssertHalves(White, Black);
    }

    [TestMethod]
    [DynamicData(nameof(BackendCases.All), typeof(BackendCases))]
    public void FrontAndBackFaces_UseDistinctStencilComparisonsAndOperations(string backend)
    {
        using BackendSession session = BackendSession.Start(backend, 64, 64);
        RenderingDevice device = session.Device;
        using StencilTarget target = new(device);
        using OffscreenDraw geometry = new(device);
        VertexArray counterClockwise = geometry.Rectangle(-1, 0, -1, 1, reverse: true);
        VertexArray clockwise = geometry.Rectangle(0, 1, -1, 1);
        VertexArray full = geometry.Rectangle(-1, 1, -1, 1);
        PipelineDepthStencilState write = Stencil(new(CompareOperator.Always, PassOperation: StencilOperation.Replace)) with
        {
            BackStencil = new(CompareOperator.Never, FailOperation: StencilOperation.Zero)
        };
        RenderPipeline writeByFace = geometry.Pipeline(target.Framebuffer, write);
        RenderPipeline equal = geometry.Pipeline(target.Framebuffer, Stencil(new(CompareOperator.Equal)));

        target.Record(list =>
        {
            device.DrawListSetStencilReference(list, 9);
            geometry.Draw(list, writeByFace, counterClockwise, Width, Height);
            geometry.Draw(list, writeByFace, clockwise, Width, Height);
        }, clearStencil: 3);
        target.AssertHalves(White, Black);

        target.Record(list =>
        {
            device.DrawListSetStencilReference(list, 9);
            geometry.Draw(list, equal, full, Width, Height);
        }, initialDepth: InitialAction.Keep);
        target.AssertHalves(White, Black);

        target.Record(list => geometry.Draw(list, equal, full, Width, Height), initialDepth: InitialAction.Keep);
        target.AssertHalves(Black, White);

        RenderPipeline flipped = geometry.Pipeline(target.Framebuffer, write, frontFace: PolygonFrontFace.Clockwise);
        target.Record(list =>
        {
            device.DrawListSetStencilReference(list, 9);
            geometry.Draw(list, flipped, counterClockwise, Width, Height);
            geometry.Draw(list, flipped, clockwise, Width, Height);
        }, clearStencil: 3);
        target.AssertHalves(Black, White);
    }

    [TestMethod]
    [DynamicData(nameof(BackendCases.All), typeof(BackendCases))]
    public void StencilPass_UsesDifferentUpdatesForStencilFailureAndDepthFailure(string backend)
    {
        using BackendSession session = BackendSession.Start(backend, 64, 64);
        RenderingDevice device = session.Device;
        using StencilTarget target = new(device);
        using OffscreenDraw geometry = new(device);
        VertexArray near = geometry.Rectangle(-1, 1, -1, 1, z: 0.25f);
        VertexArray far = geometry.Rectangle(-1, 1, -1, 1, z: 0.75f);
        VertexArray left = geometry.Rectangle(-1, 0, -1, 1);
        RenderPipeline writeDepth = geometry.Pipeline(target.Framebuffer, new(EnableDepthTest: true, EnableDepthWrite: true));
        RenderPipeline markLeft = geometry.Pipeline(target.Framebuffer,
            Stencil(new(CompareOperator.Always, PassOperation: StencilOperation.Replace)));
        RenderPipeline recordFailure = geometry.Pipeline(target.Framebuffer,
            Stencil(new(CompareOperator.Equal, FailOperation: StencilOperation.Zero,
                DepthFailOperation: StencilOperation.IncrementClamp, PassOperation: StencilOperation.Invert)) with
            { EnableDepthTest = true });
        RenderPipeline equal = geometry.Pipeline(target.Framebuffer, Stencil(new(CompareOperator.Equal)));

        target.Record(list =>
        {
            geometry.Draw(list, writeDepth, near, Width, Height);
            device.DrawListSetStencilReference(list, 4);
            geometry.Draw(list, markLeft, left, Width, Height);
        }, clearStencil: 1);

        // Left passes the stencil comparison but fails depth. Right fails stencil before depth can affect it.
        target.Record(list =>
        {
            device.DrawListSetStencilReference(list, 4);
            geometry.Draw(list, recordFailure, far, Width, Height);
        }, initialDepth: InitialAction.Keep);
        target.AssertHalves(Black, Black);

        target.Record(list =>
        {
            device.DrawListSetStencilReference(list, 5);
            geometry.Draw(list, equal, far, Width, Height);
        }, initialDepth: InitialAction.Keep);
        target.AssertHalves(White, Black);

        target.Record(list => geometry.Draw(list, equal, far, Width, Height), initialDepth: InitialAction.Keep);
        target.AssertHalves(Black, White);
    }

    [TestMethod]
    [DynamicData(nameof(BackendCases.All), typeof(BackendCases))]
    public void StencilLess_ComparesMaskedReferenceAgainstMaskedStoredValue(string backend)
    {
        using BackendSession session = BackendSession.Start(backend, 64, 64);
        RenderingDevice device = session.Device;
        using StencilTarget target = new(device);
        using OffscreenDraw geometry = new(device);
        VertexArray full = geometry.Rectangle(-1, 1, -1, 1);
        RenderPipeline less = geometry.Pipeline(target.Framebuffer, Stencil(new(CompareOperator.Less), readMask: 0x0F));

        target.Record(list =>
        {
            device.DrawListSetStencilReference(list, 0xF2);
            geometry.Draw(list, less, full, Width, Height);
        }, clearStencil: 0x37);
        target.AssertHalves(White, White);

        target.Record(list =>
        {
            device.DrawListSetStencilReference(list, 0x18);
            geometry.Draw(list, less, full, Width, Height);
        }, clearStencil: 0x37);
        target.AssertHalves(Black, Black);
    }

    [TestMethod]
    [DynamicData(nameof(BackendCases.All), typeof(BackendCases))]
    public void StencilPassOperations_ClampWrapAndInvertAtByteBoundaries(string backend)
    {
        using BackendSession session = BackendSession.Start(backend, 64, 64);
        RenderingDevice device = session.Device;
        using StencilTarget target = new(device);
        using OffscreenDraw geometry = new(device);
        VertexArray left = geometry.Rectangle(-1, 0, -1, 1);
        VertexArray full = geometry.Rectangle(-1, 1, -1, 1);
        RenderPipeline equal = geometry.Pipeline(target.Framebuffer, Stencil(new(CompareOperator.Equal)));
        (StencilOperation Operation, byte Initial, byte Expected)[] cases =
        [
            (StencilOperation.Keep, 0x72, 0x72),
            (StencilOperation.Zero, 0x72, 0),
            (StencilOperation.IncrementClamp, 0xFE, 0xFF),
            (StencilOperation.IncrementClamp, 0xFF, 0xFF),
            (StencilOperation.DecrementClamp, 1, 0),
            (StencilOperation.DecrementClamp, 0, 0),
            (StencilOperation.IncrementWrap, 0xFF, 0),
            (StencilOperation.DecrementWrap, 0, 0xFF),
            (StencilOperation.Invert, 0x5A, 0xA5)
        ];

        foreach (var (operation, initial, expected) in cases)
        {
            RenderPipeline update = geometry.Pipeline(target.Framebuffer, Stencil(new(CompareOperator.Always, PassOperation: operation)));
            target.Record(list => geometry.Draw(list, update, left, Width, Height), clearStencil: initial);
            target.Record(list =>
            {
                device.DrawListSetStencilReference(list, expected);
                geometry.Draw(list, equal, full, Width, Height);
            }, initialDepth: InitialAction.Keep);
            target.AssertHalves(White, expected == initial ? White : Black, $"{operation}, initial value {initial}");
        }
    }

    [TestMethod]
    [DynamicData(nameof(BackendCases.All), typeof(BackendCases))]
    public void StencilPipeline_RequiresStencilRatherThanJustDepth(string backend)
    {
        using BackendSession session = BackendSession.Start(backend, 64, 64);
        RenderingDevice device = session.Device;
        using Texture2D color = OffscreenDraw.Attachment(device, Width, Height);
        using Texture2D depth = OffscreenDraw.Attachment(device, Width, Height, DataFormat.Depth32Float);
        using Framebuffer noDepth = new(device, [color]);
        using Framebuffer depthOnly = new(device, [color, depth]);
        using OffscreenDraw geometry = new(device);

        Assert.ThrowsExactly<SalixBackendException>(() =>
        {
            using RenderPipeline invalid = geometry.Pipeline(noDepth, Stencil(new(CompareOperator.Always)));
        });
        Assert.ThrowsExactly<SalixBackendException>(() =>
        {
            using RenderPipeline invalid = geometry.Pipeline(depthOnly, Stencil(new(CompareOperator.Always)));
        });
    }

    [TestMethod]
    [DynamicData(nameof(BackendCases.All), typeof(BackendCases))]
    public void StencilReference_RejectsAnEndedDrawList(string backend)
    {
        using BackendSession session = BackendSession.Start(backend, 64, 64);
        RenderingDevice device = session.Device;
        using StencilTarget target = new(device);
        long ended = 0;
        target.Record(list => ended = list);

        Assert.ThrowsExactly<InvalidOperationException>(() => device.DrawListSetStencilReference(ended, 7));
    }

    private static PipelineDepthStencilState Stencil(StencilFaceState face, byte readMask = byte.MaxValue, byte writeMask = byte.MaxValue)
        => new(EnableDepthTest: false, EnableDepthWrite: false, EnableStencilTest: true,
            FrontStencil: face, BackStencil: face, StencilReadMask: readMask, StencilWriteMask: writeMask);

}
