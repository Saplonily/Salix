using System.Runtime.CompilerServices;

namespace Salix;

/// <summary>Records immediate DrawList commands for resources belonging to one graphics device.</summary>
public sealed class RenderingDevice
{
    public RenderingDevice(IRenderingDeviceBackend backend)
    {
        ArgumentNullException.ThrowIfNull(backend);
        Backend = backend;
    }

    internal IRenderingDeviceBackend Backend { get; }

    public string BackendName => Backend.BackendName;
    public GraphicsCapabilities Capabilities => Backend.Capabilities;
    public FramebufferFormat ScreenFormat => Backend.ScreenFormat;

    /// <summary>Queries the exact texture description without creating a resource or selecting an alternative.</summary>
    public TextureSupport GetTextureSupport(in TextureFormat format)
        => format.IsValidFor(Capabilities) ? Backend.GetTextureSupport(format) : default;

    internal ResourceId HandleOf(GraphicsResource resource, [CallerArgumentExpression(nameof(resource))] string? name = null)
    {
        ArgumentNullException.ThrowIfNull(resource, name);
        if (resource.Device != this)
        {
            throw new ArgumentException(SR.ResourceDeviceMismatch, name);
        }
        return resource.Handle;
    }

    internal ResourceId[] HandlesOf<T>(ReadOnlySpan<T> resources) where T : GraphicsResource
    {
        ResourceId[] handles = new ResourceId[resources.Length];
        for (int i = 0; i < resources.Length; i++)
        {
            handles[i] = HandleOf(resources[i], nameof(resources));
        }
        return handles;
    }

    public long DrawListBeginForScreen(int screenIndex = 0, ClearColor? clearColor = null, float clearDepth = 1.0f, uint clearStencil = 0)
        => Backend.DrawListBeginForScreen(screenIndex, clearColor, clearDepth, clearStencil);

    public long DrawListBegin(
        Framebuffer framebuffer,
        InitialAction initialColorAction,
        FinalAction finalColorAction,
        InitialAction initialDepthAction,
        FinalAction finalDepthAction,
        ReadOnlySpan<ClearColor> clearColors = default,
        float clearDepth = 1.0f,
        uint clearStencil = 0)
        => Backend.DrawListBegin(
            HandleOf(framebuffer),
            initialColorAction,
            finalColorAction,
            initialDepthAction,
            finalDepthAction,
            clearColors,
            clearDepth,
            clearStencil);

    public void DrawListBindRenderPipeline(long drawListId, RenderPipeline renderPipeline)
        => Backend.DrawListBindRenderPipeline(drawListId, HandleOf(renderPipeline));

    public void DrawListBindVertexArray(long drawListId, VertexArray vertexArray)
        => Backend.DrawListBindVertexArray(drawListId, HandleOf(vertexArray));

    public void DrawListBindIndexArray(long drawListId, IndexArray indexArray)
        => Backend.DrawListBindIndexArray(drawListId, HandleOf(indexArray));

    public void DrawListBindUniformSet(long drawListId, UniformSet uniformSet, uint setIndex)
        => Backend.DrawListBindUniformSet(drawListId, HandleOf(uniformSet), setIndex);

    public void DrawListSetViewport(long drawListId, float x, float y, float width, float height)
        => Backend.DrawListSetViewport(drawListId, x, y, width, height);

    public void DrawListSetScissor(long drawListId, int x, int y, int width, int height)
        => Backend.DrawListSetScissor(drawListId, x, y, width, height);

    /// <summary>Sets the stencil comparison and replacement reference. Each new draw list starts with reference zero.</summary>
    public void DrawListSetStencilReference(long drawListId, byte reference)
        => Backend.DrawListSetStencilReference(drawListId, reference);

    public void DrawListDraw(long drawListId, uint instances = 1, uint proceduralVertexCount = 0)
        => Backend.DrawListDraw(drawListId, instances, proceduralVertexCount);

    /// <summary>Draws a range of index elements relative to the start of the bound index array.</summary>
    public void DrawListDrawIndexed(long drawListId, uint indexCount, uint firstIndex = 0, uint instances = 1)
        => Backend.DrawListDrawIndexed(drawListId, indexCount, firstIndex, instances);

    public void DrawListEnd()
        => Backend.DrawListEnd();

    /// <summary>
    /// Reads back the current backbuffer and returns RGBA8 data ordered from the top row down.
    /// Call it after <see cref="DrawListEnd"/> and before presenting.
    /// </summary>
    public byte[] CaptureBackbuffer(int width, int height)
        => Backend.CaptureBackbuffer(width, height);
}
