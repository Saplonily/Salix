using Salix.IO;
using Salix.Resource;

namespace Salix.Tests.Resources;

[TestClass]
public sealed class ShaderProgramLoaderTests
{
    private static readonly byte[] Vertex = "vertex"u8.ToArray();
    private static readonly byte[] Fragment = "fragment"u8.ToArray();

    [TestMethod]
    public void UseGraphics_LoadsOnePackageAndOwnsOnlyTheProgram()
    {
        FakeRenderingDeviceBackend backend = new();
        MemoryBlobSource<string> source = new();
        using ContentManager<string> content = new(config => config.UseGraphics(new RenderingDevice(backend), source));
        FileNotFoundException failure = Assert.ThrowsExactly<FileNotFoundException>(() => content.Load<ShaderProgram>("sky"));
        Assert.AreEqual("sky.shader", failure.FileName);
        Assert.IsNull(backend.LastShaderProgram);

        source.Add("sky.shader", Package((1, [0xff]), (2, Glsl()), (3, [0xff])));
        ShaderProgram program = content.Load<ShaderProgram>("sky");
        var created = backend.LastShaderProgram!.Value;
        Assert.AreEqual(ShaderFormat.Glsl330, created.Format);
        CollectionAssert.AreEqual(new ShaderUniformBlockBinding[] { new("Camera", 4) }, created.UniformBlocks);
        CollectionAssert.AreEqual(new ShaderSamplerBinding[] { new("color", 3, 1) }, created.Samplers);
        CollectionAssert.AreEqual(Vertex, created.Vertex);
        CollectionAssert.AreEqual(Fragment, created.Fragment);
        Assert.IsEmpty(backend.FreedResources);
        content.Unload("sky");
        Assert.IsTrue(program.IsDisposed);
        Assert.HasCount(1, backend.FreedResources);
    }

    [TestMethod]
    public void MissingTargetFailsOnNativeDevicesButHeadlessAcceptsTrimmedPackages()
    {
        byte[] package = Package((3, Glsl()));
        FakeRenderingDeviceBackend backend = new(shaderFormat: ShaderFormat.Hlsl50);
        ShaderProgramLoader loader = new(new RenderingDevice(backend));
        var error = Assert.ThrowsExactly<InvalidDataException>(() => loader.LoadFromBytes(package));
        StringAssert.Contains(error.Message, "Hlsl50");
        Assert.IsNull(backend.LastShaderProgram);

        FakeRenderingDeviceBackend headless = new(shaderFormat: null);
        using ShaderProgram program = new ShaderProgramLoader(new RenderingDevice(headless)).LoadFromBytes(package);
        Assert.AreEqual(ShaderFormat.GlslEs300, headless.LastShaderProgram!.Value.Format);
    }

    [TestMethod]
    public void LoadFromBytes_RejectsMalformedPackagesBeforeCreatingAProgram()
    {
        FakeRenderingDeviceBackend backend = new();
        ShaderProgramLoader loader = new(new RenderingDevice(backend));
        byte[] payload = Glsl();
        byte[] package = Package((2, payload));
        Assert.ThrowsExactly<InvalidDataException>(() => loader.LoadFromBytes(package.AsSpan(1)));
        Assert.ThrowsExactly<InvalidDataException>(() => loader.LoadFromBytes(package.AsSpan(0, package.Length - 1)));
        Assert.ThrowsExactly<InvalidDataException>(() => loader.LoadFromBytes([.. package, 0]));
        Assert.ThrowsExactly<InvalidDataException>(() => loader.LoadFromBytes(Package((2, payload), (2, payload))));
        Assert.ThrowsExactly<InvalidDataException>(() => loader.LoadFromBytes(Package((2, [.. payload, 0]))));
        Assert.ThrowsExactly<InvalidDataException>(() => loader.LoadFromBytes(Package((2, Glsl(fragment: [0xff])))));
        Assert.ThrowsExactly<InvalidDataException>(() => loader.LoadFromBytes(Package((2, Glsl(fragment: [1, 0, 2])))));
        Assert.ThrowsExactly<InvalidDataException>(() => loader.LoadFromBytes(Package((2, Glsl(blockCount: int.MaxValue)))));
        Assert.ThrowsExactly<InvalidDataException>(() => loader.LoadFromBytes(Package((2, Glsl(samplerSlot: -1)))));
        Assert.IsNull(backend.LastShaderProgram);
    }

    private static byte[] Package(params (int Format, byte[] Payload)[] variants)
    {
        using MemoryStream stream = new();
        using BinaryWriter writer = new(stream);
        writer.Write("SSP2"u8);
        writer.Write(variants.Length);
        foreach (var (format, payload) in variants)
        {
            writer.Write(format);
            writer.Write(payload.Length);
            writer.Write(payload);
        }
        return stream.ToArray();
    }

    private static byte[] Glsl(byte[]? fragment = null, int blockCount = 1, int samplerSlot = 1)
    {
        using MemoryStream stream = new();
        using BinaryWriter writer = new(stream);
        WriteBlock(Vertex);
        WriteBlock(fragment ?? Fragment);
        writer.Write(blockCount);
        WriteBlock("Camera"u8);
        writer.Write(4);
        writer.Write(1);
        WriteBlock("color"u8);
        writer.Write(3);
        writer.Write(samplerSlot);
        return stream.ToArray();

        void WriteBlock(ReadOnlySpan<byte> block)
        {
            writer.Write(block.Length);
            writer.Write(block);
        }
    }
}
