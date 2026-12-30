using Salix.Resource;

namespace Salix.Tests.Resources;

[TestClass]
public sealed class ShaderLoaderTests
{
    [TestMethod]
    public void Load_CreatesTheRequestedStageFromSpirvAndLeavesItCallerOwned()
    {
        FakeRenderingDeviceBackend backend = new();
        RenderingDevice device = new(backend);
        ShaderLoader loader = new(device, ShaderStage.Vertex);
        byte[] spirv = [0x03, 0x02, 0x23, 0x07, 0x00, 0x00, 0x01, 0x00];
        MemoryBlobSource<string> blobs = new();
        blobs.Add("sprite.vert.spv", spirv);

        Shader shader = loader.Load("sprite.vert.spv", blobs);

        Assert.AreSame(device, shader.Device);
        Assert.AreEqual(ShaderStage.Vertex, shader.Stage);
        var created = backend.LastShaderSpirv!.Value;
        Assert.AreEqual(ShaderStage.Vertex, created.Stage);
        Assert.AreEqual("main", created.EntryPoint);
        CollectionAssert.AreEqual(spirv, created.Code);
        Assert.IsNull(backend.LastShaderProgram);
        Assert.IsEmpty(backend.FreedResources);

        shader.Dispose();

        Assert.IsTrue(shader.IsDisposed);
        Assert.HasCount(1, backend.FreedResources);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Load_PreservesBinaryPayloadAndCustomEntryPoint(bool fromBlob)
    {
        FakeRenderingDeviceBackend backend = new();
        RenderingDevice device = new(backend);
        ShaderLoader loader = new(device, ShaderStage.Fragment, entryPoint: "sprite_ps");
        byte[] spirv = [0x00, 0x80, 0xFE, 0xFF];
        MemoryBlobSource<string> blobs = new();
        blobs.Add("sprite.frag.spv", spirv);

        using Shader shader = fromBlob ? loader.Load("sprite.frag.spv", blobs) : loader.LoadFromBytes(spirv);

        Assert.AreEqual(ShaderStage.Fragment, shader.Stage);
        var created = backend.LastShaderSpirv!.Value;
        Assert.AreEqual(ShaderStage.Fragment, created.Stage);
        Assert.AreEqual("sprite_ps", created.EntryPoint);
        CollectionAssert.AreEqual(spirv, created.Code);
    }

    [TestMethod]
    public void ProgramLoader_ReleasesTemporaryStagesOnFailureAndSuccess()
    {
        FakeRenderingDeviceBackend backend = new();
        MemoryBlobSource<string> source = new();
        source.Add("sky_vs.spv", new byte[] { 1 });
        using ContentManager<string> content = new(config => config.UseGraphics(new RenderingDevice(backend), source));

        Assert.ThrowsExactly<FileNotFoundException>(() => content.Load<ShaderProgram>("sky"));
        Assert.HasCount(1, backend.FreedResources);
        source.Add("sky_ps.spv", new byte[] { 2 });
        ShaderProgram program = content.Load<ShaderProgram>("sky");
        var stages = backend.LastShaderProgram!.Value;
        Assert.Contains(stages.Vertex, backend.FreedResources);
        Assert.Contains(stages.Fragment, backend.FreedResources);
        Assert.IsFalse(program.IsDisposed);
        content.Unload("sky");
        Assert.IsTrue(program.IsDisposed);
    }

    [TestMethod]
    public void Load_MissingBlobPropagatesFileNotFoundWithoutCreatingAShader()
    {
        FakeRenderingDeviceBackend backend = new();
        ShaderLoader loader = new(new RenderingDevice(backend), ShaderStage.Vertex);
        MemoryBlobSource<string> blobs = new();

        FileNotFoundException failure = Assert.ThrowsExactly<FileNotFoundException>(() => loader.Load("missing.vert.spv", blobs));

        Assert.AreEqual("missing.vert.spv", failure.FileName);
        Assert.IsNull(backend.LastShaderSpirv);
    }
}
