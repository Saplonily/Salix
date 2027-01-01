namespace Salix.Tests.Resources;

using Salix.IO;

[TestClass]
public sealed class StorageTests
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "salix-storage-" + Guid.NewGuid().ToString("N"));

    private IStorage Create(bool onDisk) => onDisk ? new FileSystemStorage(_root) : new MemoryStorage();

    [TestCleanup]
    public void Cleanup()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task ReplacementPublishesOnlyTheCompleteVersionAndPreservesOpenReaders(bool onDisk)
    {
        IStorage storage = Create(onDisk);
        storage.WriteAllBytes("slot", [1, 2, 3]);
        using Stream previous = storage.OpenRead("slot");
        TaskCompletionSource finish = new(TaskCreationOptions.RunContinuationsAsynchronously);
        ValueTask pending = storage.WriteAsync("slot", async (stream, token) =>
        {
            await stream.WriteAsync(new byte[] { 4 }, token);
            await finish.Task;
            stream.WriteByte(5);
        });

        try
        {
            CollectionAssert.AreEqual(new byte[] { 1, 2, 3 }, storage.ReadAllBytes("slot"));
            Assert.AreEqual("slot", storage.Enumerate().Single().Path);
        }
        finally
        {
            finish.SetResult();
            await pending;
        }

        Assert.AreEqual(1, previous.ReadByte());
        IStorage reader = onDisk ? new FileSystemStorage(_root) : storage;
        CollectionAssert.AreEqual(new byte[] { 4, 5 }, await reader.ReadAllBytesAsync("slot"));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task ExceptionsAndCancellationDiscardStagedWrites(bool onDisk)
    {
        IStorage storage = Create(onDisk);
        storage.Write("save", stream => stream.WriteByte(7));
        InvalidDataException failure = new();
        Assert.AreSame(failure, Assert.ThrowsExactly<InvalidDataException>(() => storage.Write("save", stream =>
        {
            stream.WriteByte(8);
            throw failure;
        })));

        await Assert.ThrowsExactlyAsync<InvalidDataException>(async () => await storage.WriteAsync("new/slot", async (stream, token) =>
        {
            await stream.WriteAsync(new byte[] { 1 }, token);
            await Task.Yield();
            Assert.IsFalse(storage.TryGetEntry("new", out _));
            Assert.IsFalse(storage.Exists("new/slot"));
            throw failure;
        }));

        using CancellationTokenSource cancellation = new();
        await Assert.ThrowsAsync<OperationCanceledException>(async () => await storage.WriteAsync("save", (stream, token) =>
        {
            Assert.AreEqual(cancellation.Token, token);
            stream.WriteByte(9);
            cancellation.Cancel();
            return ValueTask.CompletedTask;
        }, cancellation.Token));

        CollectionAssert.AreEqual(new byte[] { 7 }, storage.ReadAllBytes("save"));
        Assert.AreEqual("save", storage.Enumerate().Single().Path);
        if (onDisk)
        {
            Assert.AreEqual("save", Directory.EnumerateFileSystemEntries(_root).Select(Path.GetFileName).Single());
        }
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task DirectoriesFollowFilesAndCannotReplaceThem(bool onDisk)
    {
        IStorage storage = Create(onDisk);
        Assert.IsFalse(storage.Enumerate().Any());
        Assert.IsFalse(storage.Delete("missing"));
        await storage.WriteAllBytesAsync("world/a/chunk", new byte[] { 1, 2 });
        storage.WriteAllBytes("world/b", []);
        storage.WriteAllBytes("worlds/other", [3]);

        Assert.IsTrue(storage.TryGetEntry("world/a", out StorageEntry folder));
        Assert.IsTrue(folder.IsDirectory);
        Assert.IsNull(folder.Size);
        Assert.IsFalse(storage.Exists("world/a"));
        Assert.IsNull(await storage.TryOpenReadAsync("world/a"));
        Assert.IsFalse(storage.Delete("world/a"));
        Assert.Throws<IOException>(() => storage.WriteAllBytes("world/a", [4]));
        Assert.Throws<IOException>(() => storage.WriteAllBytes("world/b/child", [5]));
        CollectionAssert.AreEquivalent(new[] { "world/a", "world/b" }, storage.Enumerate("world").Select(e => e.Path).ToArray());
        StorageEntry file = storage.Enumerate("world/a").Single();
        Assert.IsFalse(file.IsDirectory);
        Assert.AreEqual(2L, file.Size);
        Assert.IsNotNull(file.LastModified);
        Assert.IsTrue(await storage.DeleteAsync(file.Path));
        Assert.IsNull(await storage.TryGetEntryAsync("world/a"));
        Assert.IsFalse(storage.Enumerate("world/a").Any());
        Assert.IsTrue(storage.Delete("world/b"));
        Assert.AreEqual("worlds", storage.Enumerate().Single().Path);
        storage.WriteAllBytes("world", [6]);
        Assert.IsTrue(await storage.ExistsAsync("world"));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task SubstorageRebasesEntriesAndComposesWithBlobSources(bool onDisk)
    {
        IStorage root = Create(onDisk);
        IStorage mods = root.Substorage("content").Substorage("mods");
        IAsyncStorage asyncMods = ((IAsyncStorage)root).Substorage("content/mods");
        await asyncMods.WriteAllBytesAsync("icons/a", new byte[] { 1 });
        mods.Write("icons/b", stream => stream.WriteByte(2));
        Assert.IsTrue(root.Exists("content/mods/icons/b"));
        Assert.AreEqual("icons", mods.Enumerate().Single().Path);
        Assert.IsTrue(mods.TryGetEntry("icons/a", out StorageEntry entry));
        Assert.AreEqual("icons/a", entry.Path);
        Assert.AreEqual("icons/b", (await asyncMods.TryGetEntryAsync("icons/b"))?.Path);
        List<string> names = [];
        await foreach (StorageEntry item in asyncMods.EnumerateAsync("icons"))
        {
            names.Add(item.Path);
        }
        CollectionAssert.AreEquivalent(new[] { "icons/a", "icons/b" }, names);

        MemoryBlobSource<string> bundled = new();
        bundled.Add("icons/a", new byte[] { 3 });
        var assets = BlobSource.Overlay(mods, bundled);
        CollectionAssert.AreEqual(new byte[] { 1 }, assets.ReadAllBytes("icons/a"));
        Assert.IsTrue(await asyncMods.DeleteAsync("icons/a"));
        CollectionAssert.AreEqual(new byte[] { 3 }, await assets.ReadAllBytesAsync("icons/a"));
        Assert.AreEqual("icons/a", Assert.ThrowsExactly<BlobNotFoundException>(() => mods.ReadAllBytes("icons/a")).Key);
        BlobNotFoundException error = await Assert.ThrowsExactlyAsync<BlobNotFoundException>(
            async () => await asyncMods.ReadAllBytesAsync("icons/a"));
        Assert.AreEqual("icons/a", error.Key);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task AsyncEnumerationObservesCancellationBetweenEntries(bool onDisk)
    {
        IStorage storage = Create(onDisk);
        storage.WriteAllBytes("a", []);
        storage.WriteAllBytes("b", []);
        using CancellationTokenSource cancellation = new();
        await using var items = storage.EnumerateAsync().GetAsyncEnumerator(cancellation.Token);
        Assert.IsTrue(await items.MoveNextAsync());
        cancellation.Cancel();
        await Assert.ThrowsAsync<OperationCanceledException>(async () => await items.MoveNextAsync());
    }

    [TestMethod]
    [OSCondition(OperatingSystems.Linux)]
    public void FileStorage_DoesNotFollowLinksOutsideTheRoot()
    {
        string root = Path.Combine(_root, "data");
        Directory.CreateDirectory(root);
        string other = Directory.CreateDirectory(Path.Combine(_root, "other")).FullName;
        Directory.CreateSymbolicLink(Path.Combine(root, "link"), other);
        File.WriteAllBytes(Path.Combine(other, "outside"), [1]);
        IStorage storage = new FileSystemStorage(root);

        Assert.IsFalse(storage.Enumerate().Any());
        Assert.Throws<IOException>(() => storage.ReadAllBytes("link/outside"));
        Assert.Throws<IOException>(() => storage.WriteAllBytes("link/outside", [2]));
        Assert.Throws<IOException>(() => storage.Delete("link/outside"));
        CollectionAssert.AreEqual(new byte[] { 1 }, File.ReadAllBytes(Path.Combine(other, "outside")));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void InvalidPathsCannotEscapeOrAliasTheStorageRoot(bool onDisk)
    {
        IStorage storage = Create(onDisk);
        IStorage child = storage.Substorage("child");
        storage.WriteAllBytes("save", [1]);
        foreach (string path in new[] { "", "../save", "a/../../save", "/save", @"..\save", "a//save", "./save", "a/", "C:save", "save.", "CON.txt", ".salix-tmp-test" })
        {
            Assert.Throws<ArgumentException>(() => child.WriteAllBytes(path, [2]));
            Assert.Throws<ArgumentException>(() => storage.TryOpenRead(path, out _));
        }
        Assert.Throws<ArgumentException>(() => child.Substorage(".."));
        CollectionAssert.AreEqual(new byte[] { 1 }, storage.ReadAllBytes("save"));
    }
}
