using Salix.IO;
using Salix.Resource;

namespace Salix.Tests.Resources;

[TestClass]
public sealed class Texture2DLoaderTests
{
    [TestMethod]
    public void Load_PremultipliesOnceWithoutChangingSharedDecoderPixels()
    {
        FakeRenderingDeviceBackend backend = new();
        SharedDecoder decoder = new();
        Texture2DLoader loader = new(new RenderingDevice(backend), decoder);
        MemoryBlobSource<string> source = new();
        source.Add("sprite", decoder.Pixels);

        using Texture2D first = loader.Load("sprite", source);
        using Texture2D second = loader.Load("sprite", source);

        CollectionAssert.AreEqual(new byte[] { 188, 93, 5, 128 }, backend.LastTexture!.Value.Data);
        CollectionAssert.AreEqual(new byte[] { 255, 128, 10, 128 }, decoder.Pixels);
    }

    [TestMethod]
    public void Load_PreserveUploadsSingleChannelPixelsInTheDeclaredFormat()
    {
        FakeRenderingDeviceBackend backend = new();
        Texture2DLoader loader = new(new RenderingDevice(backend), new SingleChannelDecoder(), TextureLoadMode.Preserve);
        byte[] pixels = [10, 20, 30, 40];
        MemoryBlobSource<string> source = new();
        source.Add("mask", pixels);

        using Texture2D texture = loader.Load("mask", source);

        Assert.AreEqual(DataFormat.R8Unorm, texture.Format.Format);
        var upload = backend.LastTexture!.Value;
        Assert.AreEqual(DataFormat.R8Unorm, upload.Format.Format);
        Assert.AreEqual(2, upload.Format.Width);
        Assert.AreEqual(2, upload.Format.Height);
        CollectionAssert.AreEqual(pixels, upload.Data);
    }

    private sealed class SharedDecoder : IResourceDecoder<RawImageData>
    {
        public byte[] Pixels { get; } = [255, 128, 10, 128];

        public RawImageData Decode(ReadOnlySpan<byte> rawBytes) => new(1, 1, DataFormat.R8G8B8A8Srgb, Pixels);
    }

    private sealed class SingleChannelDecoder : IResourceDecoder<RawImageData>
    {
        public RawImageData Decode(ReadOnlySpan<byte> rawBytes) => new(2, 2, DataFormat.R8Unorm, rawBytes.ToArray());
    }
}
