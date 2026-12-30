namespace Salix.Tests;

[TestClass]
public sealed class GraphicsResourceTests
{
    [TestMethod]
    public void Dispose_ReleasesTheResourceOnceAndInvalidatesTheHandle()
    {
        FakeRenderingDeviceBackend backend = new();
        RenderingDevice device = new(backend);
        VertexBuffer buffer = new(device, 16);
        ResourceId resourceId = backend.LastCreated;

        Assert.IsTrue(resourceId.IsValid);
        Assert.IsFalse(buffer.IsDisposed);
        Assert.IsEmpty(backend.FreedResources);

        buffer.Dispose();

        Assert.IsTrue(buffer.IsDisposed);
        Assert.ThrowsExactly<ObjectDisposedException>(() => buffer.UpdateData(0, [1]));
        CollectionAssert.AreEqual(new[] { resourceId }, backend.FreedResources);

        buffer.Dispose();

        Assert.AreEqual(1, backend.FreedResources.Count);
    }

    [TestMethod]
    public void Dispose_ReleasesEveryHandleTypeThroughTheDevice()
    {
        FakeRenderingDeviceBackend backend = new();
        RenderingDevice device = new(backend);

        using Shader vertexShader = new(device, ShaderStage.Vertex, "void main(){}"u8);
        using Shader fragmentShader = new(device, ShaderStage.Fragment, "void main(){}"u8);
        using ShaderProgram program = new(device, vertexShader, fragmentShader);
        using Texture2D texture = new(device, TextureFormat.ColorAttachment(2, 2));
        using VertexBuffer vertexBuffer = new(device, 96);
        using IndexBuffer indexBuffer = new(device, 12);
        using UniformBuffer uniformBuffer = new(device, 16);
        using VertexArray vertexArray = new(device, 3, VertexPositionTextureColor.Format, [vertexBuffer]);
        using IndexArray indexArray = new(device, indexBuffer, 0, 3);
        using Sampler sampler = new(device, new SamplerState());
        using UniformSet uniformSet = new(device, [new BoundUniform(0, uniformBuffer)], program, 0);
        using Framebuffer framebuffer = new(device, [texture]);
        using RenderPipeline pipeline = new(device, program, framebuffer.Format, vertexArray.Format, RenderPrimitive.Triangles, new(), new(), new(), new());

        GraphicsResource[] resources =
        [
            vertexShader,
            fragmentShader,
            program,
            texture,
            vertexBuffer,
            indexBuffer,
            uniformBuffer,
            vertexArray,
            indexArray,
            sampler,
            uniformSet,
            framebuffer,
            pipeline
        ];

        foreach (GraphicsResource resource in resources.Reverse())
        {
            resource.Dispose();
            Assert.IsTrue(resource.IsDisposed);
            resource.Dispose();
        }

        Assert.AreEqual(resources.Length, backend.FreedResources.Count);
        Assert.AreEqual(resources.Length, backend.FreedResources.Distinct().Count());
    }

    [TestMethod]
    public void Resources_RejectForeignOrDisposedDependenciesBeforeBinding()
    {
        RenderingDevice device = new(new FakeRenderingDeviceBackend());
        RenderingDevice other = new(new FakeRenderingDeviceBackend());
        using VertexBuffer buffer = new(device, 128);
        using Texture2D color = new(device, TextureFormat.ColorAttachment(2, 2));
        using VertexArray array = new(device, 4, VertexPositionTextureColor.Format, [buffer]);
        Assert.ThrowsExactly<ArgumentException>(() => new VertexArray(other, 4, array.Format, [buffer]));
        Assert.ThrowsExactly<ArgumentException>(() => new Framebuffer(other, [color]));
        long list = other.DrawListBeginForScreen();
        Assert.ThrowsExactly<ArgumentException>(() => other.DrawListBindVertexArray(list, array));
        other.DrawListEnd();
        buffer.Dispose();
        Assert.ThrowsExactly<ObjectDisposedException>(() => new VertexArray(device, 4, array.Format, [buffer]));
    }

    [TestMethod]
    public void Device_ExposesTheBackendName()
    {
        FakeRenderingDeviceBackend backend = new();

        RenderingDevice device = new(backend);

        Assert.AreEqual("FakeRenderingDevice", device.BackendName);
    }
}
