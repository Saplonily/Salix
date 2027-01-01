namespace Salix.Tests.Resources;

using System.Diagnostics.CodeAnalysis;
using Salix.IO;
using Salix.Resource;

/// <summary>Tests for <see cref="MemoryBlobSource{TKey}"/> and its contract as a blob source.</summary>
[TestClass]
public sealed class MemoryBlobSourceTests
{
    [TestMethod]
    public void ReadAllBytes_ReturnsRegisteredBytes()
    {
        MemoryBlobSource<string> source = new();
        source.Add("a", new byte[] { 1, 2, 3 });

        CollectionAssert.AreEqual(new byte[] { 1, 2, 3 }, source.ReadAllBytes("a"));
    }

    [TestMethod]
    public void Exists_ReflectsRegisteredKeys()
    {
        MemoryBlobSource<string> source = new();
        source.Add("a", new byte[] { 1 });

        Assert.IsTrue(source.Exists("a"));
        Assert.IsFalse(source.Exists("b"));
    }

    [TestMethod]
    public void OpenRead_YieldsTheStoredBytes()
    {
        MemoryBlobSource<string> source = new();
        source.Add("a", new byte[] { 9, 8, 7 });

        using Stream stream = source.OpenRead("a");
        using MemoryStream buffer = new();
        stream.CopyTo(buffer);

        CollectionAssert.AreEqual(new byte[] { 9, 8, 7 }, buffer.ToArray());
    }

    [TestMethod]
    public void MissingKey_ThrowsBlobNotFound()
    {
        MemoryBlobSource<string> source = new();

        BlobNotFoundException failure = Assert.ThrowsExactly<BlobNotFoundException>(() => source.ReadAllBytes("missing"));
        Assert.AreEqual("missing", failure.Key);
    }

    [TestMethod]
    public void Overlay_DoesNotTreatAMappingExceptionAsAMissingBlob()
    {
        MemoryBlobSource<string> source = new();
        source.Add("a", new byte[] { 1 });
        FileNotFoundException failure = new();
        var mapped = source.MapKeys((string _) => throw failure);
        var overlay = BlobSource.Overlay(mapped, source);

        Assert.AreSame(failure, Assert.ThrowsExactly<FileNotFoundException>(() => overlay.ReadAllBytes("a")));
    }

    [TestMethod]
    public void Overlay_PropagatesReadFailureWithoutTakingOwnershipOfSources()
    {
        using BrokenSource first = new();
        MemoryBlobSource<string> fallback = new();
        fallback.Add("a", new byte[] { 1 });
        var overlay = BlobSource.Overlay(first, fallback);
        using (ContentManager<string> content = new(config => config.AddLoader(overlay.ReadAllBytes)))
        {
            Assert.ThrowsExactly<InvalidDataException>(() => content.Load<byte[]>("a"));
        }

        Assert.IsFalse(first.IsDisposed);
        Assert.IsFalse(first.Data.CanRead);
    }

    [TestMethod]
    public async Task AsyncOverlay_PropagatesReadFailureAndDisposesOnlyTheStream()
    {
        using BrokenSource first = new();
        MemoryBlobSource<string> fallback = new();
        fallback.Add("a", new byte[] { 1 });
        var overlay = BlobSource.Overlay(first, fallback);

        await Assert.ThrowsExactlyAsync<InvalidDataException>(async () => await overlay.ReadAllBytesAsync("a"));

        Assert.IsFalse(first.IsDisposed);
        Assert.IsFalse(first.Data.CanRead);
    }

    [TestMethod]
    public async Task Overlay_ExistenceQueriesDoNotConsumeAReadableStream()
    {
        using BrokenSource first = new();
        var overlay = BlobSource.Overlay(first, new MemoryBlobSource<string>());

        Assert.IsTrue(overlay.Exists("a"));
        Assert.IsTrue(await overlay.ExistsAsync("a"));
        Assert.IsTrue(first.Data.CanRead);
    }

    private sealed class BrokenSource : IBlobSource<string>, IDisposable
    {
        public bool IsDisposed { get; private set; }
        public MemoryStream Data { get; } = new("not gzip data"u8.ToArray());

        public bool TryOpenRead(string key, [NotNullWhen(true)] out Stream? stream)
        {
            stream = new System.IO.Compression.GZipStream(Data, System.IO.Compression.CompressionMode.Decompress);
            return true;
        }

        public ValueTask<Stream?> TryOpenReadAsync(string key, CancellationToken cancellationToken = default)
            => BlobSource.TryOpenReadAsValueTask(this, key, cancellationToken);

        public bool Exists(string key) => true;
        public ValueTask<bool> ExistsAsync(string key, CancellationToken cancellationToken = default)
            => ValueTask.FromResult(Exists(key));

        public byte[] ReadAllBytes(string key) => BlobSource.ReadAllBytesViaStream(this, key);
        public ValueTask<byte[]> ReadAllBytesAsync(string key, CancellationToken cancellationToken = default)
            => BlobSource.ReadAllBytesViaStreamAsync(this, key, cancellationToken);

        public void Dispose()
        {
            IsDisposed = true;
            Data.Dispose();
        }
    }

    [TestMethod]
    public void Add_ReplacesExistingBlob()
    {
        MemoryBlobSource<string> source = new();
        source.Add("a", new byte[] { 1 });
        source.Add("a", new byte[] { 2, 2 });

        CollectionAssert.AreEqual(new byte[] { 2, 2 }, source.ReadAllBytes("a"));
    }
}
