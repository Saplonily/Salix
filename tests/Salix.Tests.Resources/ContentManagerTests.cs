using Salix.IO;
using Salix.Resource;

namespace Salix.Tests.Resources;

[TestClass]
public sealed class ContentManagerTests
{
    [TestMethod]
    public void TypedAndUntypedKeysShareOneEntryUntilUnloaded()
    {
        using ContentManager<string> content = new(config => config
            .AddLoader(_ => new MemoryStream())
            .AddLoader(key => key.Length), StringComparer.OrdinalIgnoreCase);

        Asset<string, MemoryStream> asset = new("Level");
        MemoryStream first = content.Load(asset);
        Assert.AreSame(first, content.Load<MemoryStream>("level"));
        Assert.ThrowsExactly<InvalidOperationException>(() => content.Load<int>("LEVEL"));
        Assert.ThrowsExactly<InvalidOperationException>(() => content.TryGetLoaded<int>("level", out _));
        Assert.IsTrue(content.Unload("level"));
        Assert.IsFalse(first.CanRead);
        Assert.AreEqual(5, content.Load<int>("Level"));
    }

    [TestMethod]
    public void FailedLoadsCanRetryOrChangeResultType()
    {
        MemoryBlobSource<int> blobs = new();
        using ContentManager<int> content = new(config => config
            .AddLoader(blobs.ReadAllBytes)
            .AddLoader(key => key.ToString()));

        Assert.ThrowsExactly<FileNotFoundException>(() => content.Load<byte[]>(7));
        Assert.IsFalse(content.TryGetLoaded<byte[]>(7, out _));
        blobs.Add(7, new byte[] { 42 });
        CollectionAssert.AreEqual(new byte[] { 42 }, content.Load<byte[]>(7));
        Assert.ThrowsExactly<FileNotFoundException>(() => content.Load<byte[]>(8));
        Assert.AreEqual("8", content.Load<string>(8));
    }

    [TestMethod]
    public void RecursiveLoadDoesNotOverwriteOrReserveTheKey()
    {
        ContentManager<string> content = null!;
        content = new(config => config.AddLoader(key => content.Load<int>("A").ToString())
            .AddLoader(_ => 42), StringComparer.OrdinalIgnoreCase);

        Assert.ThrowsExactly<InvalidOperationException>(() => content.Load<string>("a"));
        Assert.AreEqual(42, content.Load<int>("A"));
        content.Dispose();
    }

    [TestMethod]
    public void RegistrationRequiresExplicitReplacementAndEndsWithConstruction()
    {
        ContentConfiguration<int> captured = null!;
        using ContentManager<int> content = new(config =>
        {
            captured = config;
            Assert.ThrowsExactly<InvalidOperationException>(() => config.ReplaceLoader(_ => "missing"));
            config.AddLoader(_ => "default");
            Assert.ThrowsExactly<InvalidOperationException>(() => config.AddLoader(_ => "duplicate"));
            config.ReplaceLoader(_ => "custom");
        });

        Assert.ThrowsExactly<InvalidOperationException>(() => captured.ReplaceLoader(_ => "late"));
        Assert.ThrowsExactly<InvalidOperationException>(() => content.Load<int>(1));
        Assert.AreEqual("custom", content.Load<string>(1));
    }

    [TestMethod]
    public void UnloadAllDetachesAllTypesAndOwnedInstancesBeforeReleasingTheBatch()
    {
        ContentManager<int> content = null!;
        using MemoryStream borrowed = new();
        List<MemoryStream> returned = [];
        content = new(config => config.AddLoader(_ => borrowed, returned.Add).AddLoader(key => key)
            .AddLoader(_ => "value", value =>
            {
                Assert.IsFalse(content.TryGetLoaded<MemoryStream>(1, out _));
                content.Load<int>(1);
                throw new InvalidDataException();
            }));
        content.Load<MemoryStream>(1);
        content.Load<string>(2);
        MemoryStream owned = content.Own(new MemoryStream());
        content.Own(3, _ => throw new IOException());

        var failure = Assert.ThrowsExactly<AggregateException>(content.UnloadAll);
        CollectionAssert.AreEquivalent(new[] { typeof(InvalidDataException), typeof(IOException) },
            failure.InnerExceptions.Select(e => e.GetType()).ToArray());
        Assert.IsFalse(owned.CanRead);
        Assert.IsTrue(borrowed.CanRead);
        Assert.AreSame(borrowed, returned.Single());
        Assert.IsTrue(content.TryGetLoaded<int>(1, out _));
        content.Dispose();
    }
}
