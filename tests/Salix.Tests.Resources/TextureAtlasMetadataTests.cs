namespace Salix.Tests.Resources;

using Salix.Resource;

/// <summary>Tests for the atlas text sidecar parser and region UV math (no GPU needed).</summary>
[TestClass]
public sealed class TextureAtlasMetadataTests
{
    private const string Sample = """
        # salix-atlas v1
        size 100 50
        bird 0 0 36 28
        pipe-cap 40 0 32 16
        """;

    [TestMethod]
    public void Parse_ReadsRegions()
    {
        Dictionary<string, TextureAtlasRegion> regions = TextureAtlasMetadata.Parse(Sample);

        Assert.AreEqual(2, regions.Count);
        Assert.AreEqual(new TextureAtlasRegion(0, 0, 36, 28), regions["bird"]);
        Assert.AreEqual(new TextureAtlasRegion(40, 0, 32, 16), regions["pipe-cap"]);
    }

    [TestMethod]
    public void Parse_IgnoresBlankLinesAndComments()
    {
        const string text = """
            # salix-atlas v1

            # a comment line
            size 10 10
            a 1 2 3 4
            """;

        Dictionary<string, TextureAtlasRegion> regions = TextureAtlasMetadata.Parse(text);

        Assert.AreEqual(1, regions.Count);
        Assert.AreEqual(new TextureAtlasRegion(1, 2, 3, 4), regions["a"]);
    }

    [TestMethod]
    public void Parse_MissingHeader_Throws()
    {
        Assert.ThrowsExactly<InvalidDataException>(() => TextureAtlasMetadata.Parse("a 0 0 1 1"));
    }

    [TestMethod]
    public void Parse_MalformedRegionLine_Throws()
    {
        Assert.ThrowsExactly<InvalidDataException>(() => TextureAtlasMetadata.Parse("# salix-atlas v1\na 0 0 1"));
    }

    [TestMethod]
    public void Parse_EmptyText_Throws()
    {
        Assert.ThrowsExactly<InvalidDataException>(() => TextureAtlasMetadata.Parse("   "));
    }

    [TestMethod]
    public void Region_ComputesNormalizedEdges()
    {
        TextureAtlasRegion region = new(X: 10, Y: 5, Width: 20, Height: 10);

        Assert.AreEqual(0.1f, region.Left(100), 1e-6f);
        Assert.AreEqual(0.3f, region.Right(100), 1e-6f);
        Assert.AreEqual(0.16666667f, region.Top(30), 1e-5f);
        Assert.AreEqual(0.5f, region.Bottom(30), 1e-6f);
    }
}
