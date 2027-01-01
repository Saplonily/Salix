using Salix.IO;
using Salix.Resource;
using StbImageWriteSharp;

namespace Salix.Tests.Resources;

[TestClass]
public sealed class TextureAtlasLoaderTests
{
    private const string ImageKey = "sprites/ui.sheet.png";
    private const string SidecarKey = "sprites/ui.sheet.txt";
    private static readonly byte[] Pixels = [10, 20, 30, 255, 40, 50, 60, 128];

    [TestMethod]
    [DataRow(DataFormat.R8G8B8A8Srgb)]
    [DataRow(DataFormat.R8G8B8A8Unorm)]
    public void Load_CombinesDecodedPixelsWithRegionsFromTheUtf8Sidecar(DataFormat format)
    {
        FakeRenderingDeviceBackend backend = new();
        TextureAtlasLoader loader = new(new RenderingDevice(backend), new PngImageDecoder(format));

        using TextureAtlas atlas = loader.Load(ImageKey, CreateBlobs().AtlasParts());

        Assert.AreEqual(2, atlas.Width);
        Assert.AreEqual(1, atlas.Height);
        Assert.AreEqual(format, atlas.Texture.Format.Format);
        var upload = backend.LastTexture!.Value;
        Assert.AreEqual(format, upload.Format.Format);
        Assert.AreEqual(2, upload.Format.Width);
        Assert.AreEqual(1, upload.Format.Height);
        byte[] expected = format == DataFormat.R8G8B8A8Srgb
            ? [10, 20, 30, 255, 27, 34, 42, 128]
            : [10, 20, 30, 255, 20, 25, 30, 128];
        CollectionAssert.AreEqual(expected, upload.Data);

        Assert.AreEqual(new TextureAtlasRegion(0, 0, 1, 1), atlas.GetRegion("coin"));
        Assert.IsTrue(atlas.Contains("星"));
        Assert.IsTrue(atlas.TryGetRegion("星", out TextureAtlasRegion star));
        Assert.AreEqual(new TextureAtlasRegion(1, 0, 1, 1), star);
        Assert.IsFalse(atlas.Contains("missing"));
        Assert.IsFalse(atlas.TryGetRegion("missing", out _));
        Assert.ThrowsExactly<KeyNotFoundException>(() => atlas.GetRegion("missing"));
    }

    [TestMethod]
    public void Load_PreserveKeepsPackedAtlasEdgesAndCornersOutsideTheContentRectangles()
    {
        EmbeddedResourceBlobSource source = new(typeof(TextureAtlasLoaderTests).Assembly, "Content/");
        FakeRenderingDeviceBackend backend = new();
        TextureAtlasLoader loader = new(new RenderingDevice(backend), new PngImageDecoder(), TextureLoadMode.Preserve);

        using TextureAtlas atlas = loader.Load("corners.png", source.AtlasParts());

        Assert.AreEqual(3 * 4 * 4, atlas.Width * atlas.Height);
        HashSet<(int X, int Y)> occupied = [];

        byte[] pixels = backend.LastTexture!.Value.Data;
        byte[] top = [255, 0, 0, 255, 255, 0, 0, 255, 0, 255, 0, 128, 0, 255, 0, 128];
        byte[] bottom = [0, 0, 255, 64, 0, 0, 255, 64, 255, 255, 255, 0, 255, 255, 255, 0];
        foreach (string name in new[] { "left", "right", "below" })
        {
            TextureAtlasRegion region = atlas.GetRegion(name);
            Assert.AreEqual((2, 2), (region.Width, region.Height));
            Assert.IsTrue(region.X >= 1 && region.X + region.Width < atlas.Width);
            Assert.IsTrue(region.Y >= 1 && region.Y + region.Height < atlas.Height);
            for (int y = -1; y <= region.Height; y++)
            {
                for (int x = -1; x <= region.Width; x++)
                {
                    Assert.IsTrue(occupied.Add((region.X + x, region.Y + y)), "Atlas borders must not overlap.");
                }
                int offset = ((region.Y + y) * atlas.Width + region.X - 1) * 4;
                CollectionAssert.AreEqual(y <= 0 ? top : bottom, pixels[offset..(offset + 16)], $"{name}, row {y}");
            }
        }
    }

    [TestMethod]
    public void Dispose_ReleasesTheOwnedTextureExactlyOnce()
    {
        FakeRenderingDeviceBackend backend = new();
        TextureAtlasLoader loader = new(new RenderingDevice(backend), new PngImageDecoder());
        TextureAtlas atlas = loader.Load(ImageKey, CreateBlobs().AtlasParts());

        Assert.IsFalse(atlas.Texture.IsDisposed);
        Assert.IsEmpty(backend.FreedResources);

        atlas.Dispose();
        atlas.Dispose();

        Assert.IsTrue(atlas.Texture.IsDisposed);
        Assert.HasCount(1, backend.FreedResources);
    }

    [TestMethod]
    public void Load_MissingSidecarPropagatesFileNotFoundWithoutLeakingTheTexture()
    {
        FakeRenderingDeviceBackend backend = new();
        TextureAtlasLoader loader = new(new RenderingDevice(backend), new PngImageDecoder());
        MemoryBlobSource<string> blobs = new();
        blobs.Add(ImageKey, EncodeImage());

        FileNotFoundException failure = Assert.ThrowsExactly<FileNotFoundException>(() => loader.Load(ImageKey, blobs.AtlasParts()));

        Assert.AreEqual(SidecarKey, failure.FileName);
        AssertNoTextureLeak(backend);
    }

    [TestMethod]
    public void Load_SidecarWithoutRequiredHeaderFailsWithoutLeakingTheTexture()
    {
        FakeRenderingDeviceBackend backend = new();
        TextureAtlasLoader loader = new(new RenderingDevice(backend), new PngImageDecoder());
        MemoryBlobSource<string> blobs = CreateBlobs();
        blobs.Add(SidecarKey, "coin 0 0 1 1"u8.ToArray());

        Assert.ThrowsExactly<InvalidDataException>(() => loader.Load(ImageKey, blobs.AtlasParts()));

        AssertNoTextureLeak(backend);
    }

    [TestMethod]
    public void Load_UndecodableImageDoesNotUploadATexture()
    {
        FakeRenderingDeviceBackend backend = new();
        TextureAtlasLoader loader = new(new RenderingDevice(backend), new PngImageDecoder());
        MemoryBlobSource<string> blobs = CreateBlobs();
        blobs.Add(ImageKey, "not a PNG"u8.ToArray());

        Assert.ThrowsExactly<InvalidDataException>(() => loader.Load(ImageKey, blobs.AtlasParts()));

        Assert.IsNull(backend.LastTexture);
        Assert.IsEmpty(backend.FreedResources);
    }

    [TestMethod]
    public void IntegerAssetCanCombinePartsFromIndependentSources()
    {
        MemoryBlobSource<string> overrides = new();
        overrides.Add("7-Regions", "# salix-atlas v1\ncustom 0 0 2 1"u8.ToArray());
        MemoryBlobSource<string> packed = new();
        packed.Add("7-Image", EncodeImage());
        packed.Add("7-Regions", "invalid"u8.ToArray());
        var parts = BlobSource.Overlay(overrides, packed)
            .MapKeys(((int Key, AtlasPart Part) part) => $"{part.Key}-{part.Part}");
        TextureAtlasLoader loader = new(new RenderingDevice(new FakeRenderingDeviceBackend()), new PngImageDecoder());
        using ContentManager<int> content = new(config => config.AddLoader(parts, loader.Load));

        TextureAtlas atlas = content.Load<TextureAtlas>(7);
        Assert.AreEqual(new TextureAtlasRegion(0, 0, 2, 1), atlas.GetRegion("custom"));
        content.UnloadAll();
        Assert.IsTrue(atlas.Texture.IsDisposed);
    }

    private static MemoryBlobSource<string> CreateBlobs()
    {
        MemoryBlobSource<string> blobs = new();
        blobs.Add(ImageKey, EncodeImage());
        blobs.Add(SidecarKey, "# salix-atlas v1\nsize 2 1\ncoin 0 0 1 1\n星 1 0 1 1"u8.ToArray());
        return blobs;
    }

    private static byte[] EncodeImage()
    {
        using MemoryStream stream = new();
        new ImageWriter().WritePng(Pixels, 2, 1, ColorComponents.RedGreenBlueAlpha, stream);
        return stream.ToArray();
    }

    private static void AssertNoTextureLeak(FakeRenderingDeviceBackend backend)
    {
        // A loader may reject the sidecar before uploading, but any allocation must be released.
        Assert.HasCount(backend.LastTexture is null ? 0 : 1, backend.FreedResources);
    }
}
