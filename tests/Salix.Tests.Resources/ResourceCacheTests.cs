namespace Salix.Tests.Resources;

using Salix.IO;
using Salix.Resource;

/// <summary>
/// Tests for <see cref="ResourceCache{TKey, TResource}"/>: it loads once per key, exposes loaded entries, and reports
/// unloads through the callback exactly once per resource.
/// </summary>
[TestClass]
public sealed class ResourceCacheTests
{
    /// <summary>Counts loads and lets a test observe the cached instance.</summary>
    private sealed class CountingLoader : IResourceLoader<string, string>
    {
        private readonly IBlobSource<string> _source;

        public CountingLoader(IBlobSource<string> source) => _source = source;

        public int LoadCount { get; private set; }

        public string Load(string key)
        {
            LoadCount++;
            return _source.Exists(key) ? System.Text.Encoding.UTF8.GetString(_source.ReadAllBytes(key)) : $"empty:{key}";
        }
    }

    private static MemoryBlobSource<string> Source(params (string Key, string Value)[] entries)
    {
        MemoryBlobSource<string> source = new();

        foreach ((string key, string value) in entries)
        {
            source.Add(key, System.Text.Encoding.UTF8.GetBytes(value));
        }

        return source;
    }

    [TestMethod]
    public void GetOrLoad_LoadsOncePerKey()
    {
        CountingLoader loader = new(Source(("a", "alpha")));
        using ResourceCache<string, string> cache = new(loader);

        string first = cache.GetOrLoad("a");
        string second = cache.GetOrLoad("a");

        Assert.AreEqual("alpha", first);
        Assert.AreSame(first, second);
        Assert.AreEqual(1, loader.LoadCount);
    }

    [TestMethod]
    public void TryGetLoaded_ReportsOnlyLoadedKeys()
    {
        CountingLoader loader = new(Source(("a", "alpha")));
        using ResourceCache<string, string> cache = new(loader);

        Assert.IsFalse(cache.TryGetLoaded("a", out _));

        cache.GetOrLoad("a");

        Assert.IsTrue(cache.TryGetLoaded("a", out string? loaded));
        Assert.AreEqual("alpha", loaded);
    }

    [TestMethod]
    public void Unload_InvokesCallbackOnceAndForgetsTheResource()
    {
        CountingLoader loader = new(Source(("a", "alpha")));
        List<string> unloaded = [];
        using ResourceCache<string, string> cache = new(loader, unloaded.Add);

        cache.GetOrLoad("a");

        Assert.IsTrue(cache.Unload("a"));
        Assert.IsFalse(cache.Unload("a"));
        CollectionAssert.AreEqual(new[] { "alpha" }, unloaded);
        Assert.IsFalse(cache.TryGetLoaded("a", out _));
    }

    [TestMethod]
    public void UnloadAll_AttemptsEveryCallbackAndRemovesEntriesWhenCallbacksFail()
    {
        InvalidOperationException alphaFailure = new("alpha");
        InvalidOperationException betaFailure = new("beta");
        List<string> unloaded = [];
        ResourceCache<string, string> cache = new(new CountingLoader(Source(("a", "alpha"), ("b", "beta"), ("c", "gamma"))), resource =>
        {
            unloaded.Add(resource);
            switch (resource)
            {
            case "alpha":
                throw alphaFailure;
            case "beta":
                throw betaFailure;
            }
        });

        cache.GetOrLoad("a");
        cache.GetOrLoad("b");
        cache.GetOrLoad("c");

        AggregateException failure = Assert.ThrowsExactly<AggregateException>(cache.UnloadAll);

        CollectionAssert.AreEquivalent(new Exception[] { alphaFailure, betaFailure }, failure.InnerExceptions.ToArray());
        Assert.IsFalse(cache.TryGetLoaded("a", out _));
        Assert.IsFalse(cache.TryGetLoaded("b", out _));
        Assert.IsFalse(cache.TryGetLoaded("c", out _));
        cache.UnloadAll();
        cache.Dispose();
        CollectionAssert.AreEquivalent(new[] { "alpha", "beta", "gamma" }, unloaded);
    }

    [TestMethod]
    public void UnloadAll_DetachesTheBatchBeforeCallbacksAndKeepsReentrantLoads()
    {
        CountingLoader loader = new(Source(("a", "alpha"), ("b", "beta")));
        List<string> unloaded = [];
        ResourceCache<string, string> cache = null!;
        cache = new(loader, resource =>
        {
            unloaded.Add(resource);
            if (unloaded.Count == 1)
            {
                Assert.IsFalse(cache.TryGetLoaded("a", out _));
                Assert.IsFalse(cache.TryGetLoaded("b", out _));
                cache.UnloadAll();
                cache.GetOrLoad("a");
            }
        });

        cache.GetOrLoad("a");
        cache.GetOrLoad("b");
        cache.UnloadAll();

        Assert.AreEqual(3, loader.LoadCount);
        Assert.IsTrue(cache.TryGetLoaded("a", out _));
        Assert.IsFalse(cache.TryGetLoaded("b", out _));
        CollectionAssert.AreEquivalent(new[] { "alpha", "beta" }, unloaded);

        cache.Dispose();
        CollectionAssert.AreEquivalent(new[] { "alpha", "beta", "alpha" }, unloaded);
    }

    [TestMethod]
    public void Dispose_UnloadsEveryCachedResource()
    {
        CountingLoader loader = new(Source(("a", "alpha"), ("b", "beta")));
        List<string> unloaded = [];
        ResourceCache<string, string> cache = new(loader, unloaded.Add);

        cache.GetOrLoad("a");
        cache.GetOrLoad("b");
        cache.Dispose();

        CollectionAssert.AreEquivalent(new[] { "alpha", "beta" }, unloaded);
    }

    [TestMethod]
    public void Dispose_AttemptsEveryCallbackAndStaysDisposedWhenACallbackFails()
    {
        InvalidOperationException callbackFailure = new("alpha");
        List<string> unloaded = [];
        ResourceCache<string, string> cache = null!;
        cache = new(new CountingLoader(Source(("a", "alpha"), ("b", "beta"))), resource =>
        {
            unloaded.Add(resource);
            Assert.ThrowsExactly<ObjectDisposedException>(() => cache.GetOrLoad("a"));
            cache.Dispose();
            if (resource == "alpha")
            {
                throw callbackFailure;
            }
        });

        cache.GetOrLoad("a");
        cache.GetOrLoad("b");

        AggregateException failure = Assert.ThrowsExactly<AggregateException>(cache.Dispose);

        CollectionAssert.AreEqual(new Exception[] { callbackFailure }, failure.InnerExceptions.ToArray());
        Assert.ThrowsExactly<ObjectDisposedException>(() => cache.GetOrLoad("a"));
        Assert.ThrowsExactly<ObjectDisposedException>(cache.UnloadAll);
        cache.Dispose();
        CollectionAssert.AreEquivalent(new[] { "alpha", "beta" }, unloaded);
    }

    [TestMethod]
    public void AfterDispose_GetOrLoad_Throws()
    {
        CountingLoader loader = new(Source(("a", "alpha")));
        ResourceCache<string, string> cache = new(loader);
        cache.GetOrLoad("a");
        cache.Dispose();

        Assert.ThrowsExactly<ObjectDisposedException>(() => cache.GetOrLoad("a"));
    }

    [TestMethod]
    public void Dispose_IsIdempotent()
    {
        CountingLoader loader = new(Source(("a", "alpha")));
        List<string> unloaded = [];
        ResourceCache<string, string> cache = new(loader, unloaded.Add);
        cache.GetOrLoad("a");

        cache.Dispose();
        cache.Dispose();

        CollectionAssert.AreEqual(new[] { "alpha" }, unloaded);
    }

    [TestMethod]
    public void MissingKey_CachesTheLoadersPlaceholder()
    {
        CountingLoader loader = new(Source());
        using ResourceCache<string, string> cache = new(loader.Load);

        Assert.AreEqual("empty:missing", cache.GetOrLoad("missing"));
        Assert.AreEqual("empty:missing", cache.GetOrLoad("missing"));
        Assert.AreEqual(1, loader.LoadCount);
    }
}
