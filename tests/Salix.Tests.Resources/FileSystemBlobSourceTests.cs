namespace Salix.Tests.Resources;

using Salix.IO;

/// <summary>
/// Tests for <see cref="FileSystemBlobSource"/>. Each test uses its own temporary directory so it stays isolated, and the
/// directory is deleted afterwards.
/// </summary>
[TestClass]
public sealed class FileSystemBlobSourceTests
{
    private string _root = null!;

    [TestInitialize]
    public void CreateRoot()
    {
        _root = Path.Combine(Path.GetTempPath(), "salix-resource-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
    }

    [TestCleanup]
    public void DeleteRoot()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    [TestMethod]
    public void ReadAllBytes_ReadsAFileUnderTheRoot()
    {
        File.WriteAllBytes(Path.Combine(_root, "asset.bin"), [1, 2, 3, 4]);
        FileSystemBlobSource source = new(_root);

        CollectionAssert.AreEqual(new byte[] { 1, 2, 3, 4 }, source.ReadAllBytes("asset.bin"));
    }

    [TestMethod]
    public async Task AsyncReads_RespectTheRootAndReportMissingKeys()
    {
        FileSystemBlobSource source = new(_root);
        File.WriteAllBytes(Path.Combine(_root, "asset.bin"), [5, 6]);
        CollectionAssert.AreEqual(new byte[] { 5, 6 }, await source.ReadAllBytesAsync("asset.bin"));
        await using Stream stream = await source.OpenReadAsync("asset.bin");
        Assert.AreEqual(5, stream.ReadByte());

        string missing = Path.Combine("sub", "missing.bin");
        Assert.IsNull(await source.TryOpenReadAsync(missing));
        BlobNotFoundException failure = await Assert.ThrowsExactlyAsync<BlobNotFoundException>(
            async () => await source.ReadAllBytesAsync(missing));
        Assert.AreEqual(missing, failure.Key);
        await Assert.ThrowsExactlyAsync<IOException>(async () => await source.OpenReadAsync(Path.Combine("..", "escape.bin")));
    }

    [TestMethod]
    public void ReadAllBytes_ReadsANestedRelativePath()
    {
        Directory.CreateDirectory(Path.Combine(_root, "sub"));
        File.WriteAllBytes(Path.Combine(_root, "sub", "asset.bin"), [5, 6]);
        FileSystemBlobSource source = new(_root);

        CollectionAssert.AreEqual(new byte[] { 5, 6 }, source.ReadAllBytes(Path.Combine("sub", "asset.bin")));
    }

    [TestMethod]
    public void Exists_ReflectsFilesOnDisk()
    {
        File.WriteAllBytes(Path.Combine(_root, "asset.bin"), [1]);
        FileSystemBlobSource source = new(_root);

        Assert.IsTrue(source.Exists("asset.bin"));
        Assert.IsFalse(source.Exists("missing.bin"));
    }

    [TestMethod]
    public void MissingFile_ThrowsBlobNotFound()
    {
        FileSystemBlobSource source = new(_root);

        BlobNotFoundException failure = Assert.ThrowsExactly<BlobNotFoundException>(() => source.ReadAllBytes("missing.bin"));
        Assert.AreEqual("missing.bin", failure.Key);
    }

    [TestMethod]
    public void Overlay_SkipsMissingDirectoriesButNotOpenErrors()
    {
        FileSystemBlobSource files = new(_root);
        MemoryBlobSource<string> fallback = new();
        string nested = Path.Combine("sub", "asset.bin");
        fallback.Add(nested, new byte[] { 3 });
        IBlobSource<string> source = BlobSource.Overlay(files, fallback);

        CollectionAssert.AreEqual(new byte[] { 3 }, source.ReadAllBytes(nested));
        Assert.IsFalse(source.TryOpenRead("missing", out _));
        Assert.ThrowsExactly<BlobNotFoundException>(() => source.OpenRead("missing"));
        Directory.CreateDirectory(Path.Combine(_root, nested));
        Assert.ThrowsExactly<UnauthorizedAccessException>(() => source.ReadAllBytes(nested));
    }

    [TestMethod]
    public void TraversalOutsideRoot_IsRejected()
    {
        FileSystemBlobSource source = new(_root);

        // A key that climbs out of the root must be rejected before any file system access.
        Assert.ThrowsExactly<IOException>(() => source.ReadAllBytes(Path.Combine("..", "escape.bin")));
    }

    [TestMethod]
    public void SiblingDirectoryWithTheSamePrefix_IsRejected()
    {
        // "<root>-sibling" shares the root's name prefix but is not inside it; the separator-aware check must reject it.
        string sibling = _root + "-sibling";
        Directory.CreateDirectory(sibling);

        try
        {
            File.WriteAllBytes(Path.Combine(sibling, "asset.bin"), [1]);
            FileSystemBlobSource source = new(_root);

            Assert.ThrowsExactly<IOException>(() => source.ReadAllBytes(Path.Combine("..", Path.GetFileName(sibling), "asset.bin")));
        }
        finally
        {
            Directory.Delete(sibling, recursive: true);
        }
    }
}
