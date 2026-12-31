using Salix.Resource;

namespace Salix.Tests.Resources;

[TestClass]
public sealed class ShaderProgramLoaderTests
{
    private static readonly byte[] Vertex = [3, 2, 35, 7, 0, 0, 1, 0];
    private static readonly byte[] Fragment = [3, 2, 35, 7, 0, 0, 2, 0];

    [TestMethod]
    public void UseGraphics_LoadsOnePackageAndOwnsOnlyTheProgram()
    {
        FakeRenderingDeviceBackend backend = new();
        MemoryBlobSource<string> source = new();
        using ContentManager<string> content = new(config => config.UseGraphics(new RenderingDevice(backend), source));
        FileNotFoundException failure = Assert.ThrowsExactly<FileNotFoundException>(() => content.Load<ShaderProgram>("sky"));
        Assert.AreEqual("sky.shader", failure.FileName);
        Assert.IsNull(backend.LastShaderProgram);

        source.Add("sky.shader", Package());
        ShaderProgram program = content.Load<ShaderProgram>("sky");
        var created = backend.LastShaderProgram!.Value;
        Assert.AreEqual("Vertex", created.VertexEntry);
        Assert.AreEqual("Pixel", created.FragmentEntry);
        CollectionAssert.AreEqual(Vertex, created.Vertex);
        CollectionAssert.AreEqual(Fragment, created.Fragment);
        Assert.IsEmpty(backend.FreedResources);
        content.Unload("sky");
        Assert.IsTrue(program.IsDisposed);
        Assert.HasCount(1, backend.FreedResources);
    }

    [TestMethod]
    public void LoadFromBytes_RejectsMalformedPackagesBeforeCreatingAProgram()
    {
        FakeRenderingDeviceBackend backend = new();
        ShaderProgramLoader loader = new(new RenderingDevice(backend));
        byte[] package = Package();
        Assert.ThrowsExactly<InvalidDataException>(() => loader.LoadFromBytes(package.AsSpan(1)));
        Assert.ThrowsExactly<InvalidDataException>(() => loader.LoadFromBytes(package.AsSpan(0, package.Length - 1)));
        Assert.ThrowsExactly<InvalidDataException>(() => loader.LoadFromBytes([.. package, 0]));
        Assert.ThrowsExactly<InvalidDataException>(() => loader.LoadFromBytes(Package(fragmentEntry: "")));
        Assert.ThrowsExactly<InvalidDataException>(() => loader.LoadFromBytes(Package(fragmentCode: [3, 2, 35, 7, 1])));
        Assert.IsNull(backend.LastShaderProgram);
    }

    private static byte[] Package(string fragmentEntry = "Pixel", byte[]? fragmentCode = null)
    {
        using MemoryStream stream = new();
        using BinaryWriter writer = new(stream);
        writer.Write("SSP1"u8);
        WriteBlock("Vertex"u8);
        WriteBlock(Vertex);
        WriteBlock(System.Text.Encoding.UTF8.GetBytes(fragmentEntry));
        WriteBlock(fragmentCode ?? Fragment);
        return stream.ToArray();

        void WriteBlock(ReadOnlySpan<byte> block)
        {
            writer.Write(block.Length);
            writer.Write(block);
        }
    }
}
