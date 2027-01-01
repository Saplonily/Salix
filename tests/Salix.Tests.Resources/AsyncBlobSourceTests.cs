namespace Salix.Tests.Resources;

using System.Diagnostics.CodeAnalysis;
using Salix.IO;

[TestClass]
public sealed class AsyncBlobSourceTests
{
    [TestMethod]
    public async Task AsyncOnlySource_TransfersOpenedStreamsButDisposesProbesAndWholeReads()
    {
        MemoryStream data = new([1, 2]);
        var source = new AsyncSource(key => key == "asset" ? data : null);

        Assert.IsTrue(await source.ExistsAsync("asset"));
        Assert.IsFalse(data.CanRead);
        data = new([3, 4]);
        CollectionAssert.AreEqual(new byte[] { 3, 4 }, await source.ReadAllBytesAsync("asset"));
        Assert.IsFalse(data.CanRead);
        data = new([5]);
        await using Stream opened = await source.OpenReadAsync("asset");
        Assert.AreEqual(5, opened.ReadByte());
    }

    [TestMethod]
    public async Task OpenRead_DistinguishesEmptyBlobsFromMissingLogicalKeys()
    {
        MemoryBlobSource<string> memory = new();
        memory.Add("1.bin", ReadOnlyMemory<byte>.Empty);
        var source = memory.MapKeys((int id) => $"{id}.bin");

        using Stream empty = source.OpenRead(1);
        await using Stream asyncEmpty = await source.OpenReadAsync(1);
        Assert.AreEqual(-1, empty.ReadByte());
        Assert.AreEqual(-1, asyncEmpty.ReadByte());

        Assert.IsFalse(source.TryOpenRead(2, out Stream? missing));
        Assert.IsNull(missing);
        Assert.IsNull(await source.TryOpenReadAsync(2));
        Assert.AreEqual(2, Assert.ThrowsExactly<BlobNotFoundException>(() => source.OpenRead(2)).Key);
        BlobNotFoundException error = await Assert.ThrowsExactlyAsync<BlobNotFoundException>(async () => await source.OpenReadAsync(2));
        Assert.AreEqual(2, error.Key);
    }

    [TestMethod]
    public async Task MixedOverlay_MapsKeysAndFallsBackOnlyOnMissingBlobs()
    {
        IOException failure = new();
        var patches = new AsyncSource(key => key switch
        {
            "1.bin" => new MemoryStream([1]),
            "3.bin" => throw failure,
            _ => null,
        });
        MemoryBlobSource<string> bundled = new();
        bundled.Add("1.bin", new byte[] { 9 });
        bundled.Add("2.bin", new byte[] { 2 });
        bundled.Add("3.bin", new byte[] { 3 });
        var source = BlobSource.Overlay(patches, bundled).MapKeys((int id) => $"{id}.bin");

        CollectionAssert.AreEqual(new byte[] { 1 }, await source.ReadAllBytesAsync(1));
        CollectionAssert.AreEqual(new byte[] { 2 }, await source.ReadAllBytesAsync(2));
        Assert.IsTrue(await source.ExistsAsync(2));
        Assert.AreSame(failure, await Assert.ThrowsExactlyAsync<IOException>(async () => await source.OpenReadAsync(3)));
        Assert.IsFalse(await source.ExistsAsync(4));
        Assert.IsNull(await source.TryOpenReadAsync(4));
        await Assert.ThrowsExactlyAsync<BlobNotFoundException>(async () => await source.ReadAllBytesAsync(4));
    }

    [TestMethod]
    public async Task EmptyOverlay_DistinguishesMissingBlobsFromCancellation()
    {
        IBlobSource<string> source = BlobSource.Overlay<string>();
        Assert.IsNull(await source.TryOpenReadAsync("a"));
        await Assert.ThrowsAsync<OperationCanceledException>(
            async () => await source.TryOpenReadAsync("a", new CancellationToken(canceled: true)));
    }

    [TestMethod]
    public async Task SynchronousComposition_PreservesSpecializedAsyncOpens()
    {
        var mapped = new DualSource().MapKeys((int id) => $"{id}.bin");
        IBlobSource<int> source = BlobSource.Overlay(mapped, new MemoryBlobSource<int>());

        CollectionAssert.AreEqual(new byte[] { 1 }, source.ReadAllBytes(7));
        CollectionAssert.AreEqual(new byte[] { 2 }, await source.ReadAllBytesAsync(7));
    }

    [TestMethod]
    public async Task CancellationAfterOpen_InterruptsCopyAndDisposesStream()
    {
        using CancellationTokenSource cancellation = new();
        MemoryStream data = new([1, 2]);
        var patches = new AsyncSource(_ =>
        {
            cancellation.Cancel();
            return data;
        });
        var source = BlobSource.Overlay(patches, new MemoryBlobSource<string>()).MapKeys((int id) => $"{id}.bin");

        OperationCanceledException error = await Assert.ThrowsAsync<OperationCanceledException>(
            async () => await source.ReadAllBytesAsync(1, cancellation.Token));
        Assert.AreEqual(cancellation.Token, error.CancellationToken);
        Assert.IsFalse(data.CanRead);
    }

    private class AsyncSource : IAsyncBlobSource<string>
    {
        private readonly Func<string, Stream?> _open;

        public AsyncSource(Func<string, Stream?> open) => _open = open;

        public async ValueTask<Stream?> TryOpenReadAsync(string key, CancellationToken cancellationToken = default)
        {
            await Task.Yield();
            cancellationToken.ThrowIfCancellationRequested();
            return _open(key);
        }

        public ValueTask<bool> ExistsAsync(string key, CancellationToken cancellationToken = default)
            => BlobSource.ExistsViaOpenAsync(this, key, cancellationToken);

        public ValueTask<byte[]> ReadAllBytesAsync(string key, CancellationToken cancellationToken = default)
            => BlobSource.ReadAllBytesViaStreamAsync(this, key, cancellationToken);
    }

    private sealed class DualSource : AsyncSource, IBlobSource<string>
    {
        public DualSource() : base(key => key == "7.bin" ? new MemoryStream([2]) : null) { }

        public bool TryOpenRead(string key, [NotNullWhen(true)] out Stream? stream)
        {
            stream = key == "7.bin" ? new MemoryStream([1]) : null;
            return stream is not null;
        }

        public bool Exists(string key) => BlobSource.ExistsViaOpen(this, key);
        public byte[] ReadAllBytes(string key) => BlobSource.ReadAllBytesViaStream(this, key);
    }
}
