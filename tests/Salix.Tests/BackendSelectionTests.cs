namespace Salix.Tests;

[TestClass]
public sealed class BackendSelectionTests
{
    [TestMethod]
    public void Build_RequiresBothBackendInstances()
    {
        HostHarness harness = new();

        Assert.ThrowsExactly<InvalidOperationException>(() => SalixApplicationBuilder.Create().Build());
        Assert.ThrowsExactly<InvalidOperationException>(() => SalixApplicationBuilder.Create().UsePlatform(harness.Platform).Build());
        Assert.ThrowsExactly<InvalidOperationException>(() => SalixApplicationBuilder.Create().UseGraphics(harness.Graphics).Build());
    }

    [TestMethod]
    public void Build_SnapshotsConfigurationBeforeStartup()
    {
        HostHarness host = new();
        SalixApplicationBuilder builder = SalixApplicationBuilder.Create()
            .UsePlatform(host.Platform)
            .UseGraphics(host.Graphics)
            .ConfigureWindow(window => window.Title = "Original")
            .ConfigureGraphics(graphics => graphics.VerticalSync = VerticalSyncMode.Off)
            .ConfigureLoop(loop => loop.FixedUpdateRate = 60);
        using SalixApplication app = builder.Build();
        builder.ConfigureWindow(window => window.Title = "Changed")
            .ConfigureGraphics(graphics => graphics.VerticalSync = VerticalSyncMode.On)
            .ConfigureLoop(loop => loop.FixedUpdateRate = 0);

        app.Start(host.Game);
        app.Tick(1.0 / 60);
        Assert.AreEqual("Original", host.Game.Window.Title);
        Assert.AreEqual(60, host.Game.Context.FixedUpdateRate);
        Assert.HasCount(1, host.Game.FixedUpdates);
        Assert.AreEqual(VerticalSyncMode.Off, host.Graphics.Presents.Single());
    }

    [TestMethod]
    public void BuilderMethods_RejectNullArguments()
    {
        SalixApplicationBuilder builder = SalixApplicationBuilder.Create();

        Assert.ThrowsExactly<ArgumentNullException>(() => builder.UsePlatform(null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => builder.UseGraphics(null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => builder.ConfigureWindow(null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => builder.ConfigureGraphics(null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => builder.ConfigureLoop(null!));
    }
}

[TestClass]
[DoNotParallelize]
public sealed class DesktopSelectionTests
{
    private readonly string? _headless = Environment.GetEnvironmentVariable("SALIX_HEADLESS");
    private readonly string? _graphics = Environment.GetEnvironmentVariable("SALIX_GRAPHICS");

    [TestCleanup]
    public void RestoreEnvironment()
    {
        Environment.SetEnvironmentVariable("SALIX_HEADLESS", _headless);
        Environment.SetEnvironmentVariable("SALIX_GRAPHICS", _graphics);
    }

    [TestMethod]
    public void DesktopAssets_ResolveRelativeToApplicationBeforeStartup()
    {
        string root = $"assets-{Guid.NewGuid():N}";
        string directory = Path.Combine(AppContext.BaseDirectory, root);
        string workingDirectory = Environment.CurrentDirectory;
        Directory.CreateDirectory(directory);
        try
        {
            Environment.CurrentDirectory = directory;
            File.WriteAllBytes(Path.Combine(directory, "level.bin"), [1, 2]);
            var assets = SalixDesktop.CreateAssetSource(root);
            CollectionAssert.AreEqual(new byte[] { 1, 2 }, assets.ReadAllBytes("level.bin"));
            Assert.IsFalse(assets.Exists("missing.bin"));
        }
        finally
        {
            Environment.CurrentDirectory = workingDirectory;
            Directory.Delete(directory, recursive: true);
        }
    }

    [TestMethod]
    public void DesktopStorage_RejectsPathsAsApplicationIdentifiers()
    {
        Assert.Throws<ArgumentException>(() => SalixDesktop.CreateUserStorage("../other"));
        Assert.Throws<ArgumentException>(() => SalixDesktop.CreateCacheStorage(Path.GetTempPath()));
    }

    [TestMethod]
    [OSCondition(OperatingSystems.Linux)]
    public void DesktopStorage_UsesSeparateXdgRoots()
    {
        string? data = Environment.GetEnvironmentVariable("XDG_DATA_HOME");
        string? cache = Environment.GetEnvironmentVariable("XDG_CACHE_HOME");
        DirectoryInfo root = Directory.CreateTempSubdirectory();
        try
        {
            Environment.SetEnvironmentVariable("XDG_DATA_HOME", Path.Combine(root.FullName, "data"));
            Environment.SetEnvironmentVariable("XDG_CACHE_HOME", Path.Combine(root.FullName, "cache"));
            SalixDesktop.CreateUserStorage("game").WriteAllBytes("item", [1]);
            SalixDesktop.CreateCacheStorage("game").WriteAllBytes("item", [2]);
            CollectionAssert.AreEqual(new byte[] { 1 }, File.ReadAllBytes(Path.Combine(root.FullName, "data", "game", "item")));
            CollectionAssert.AreEqual(new byte[] { 2 }, File.ReadAllBytes(Path.Combine(root.FullName, "cache", "game", "item")));
        }
        finally
        {
            Environment.SetEnvironmentVariable("XDG_DATA_HOME", data);
            Environment.SetEnvironmentVariable("XDG_CACHE_HOME", cache);
            root.Delete(recursive: true);
        }
    }

    [TestMethod]
    public void Headless_OverridesGraphicsSelectionAndAllowsExplicitOverrides()
    {
        Environment.SetEnvironmentVariable("SALIX_HEADLESS", "1");
        Environment.SetEnvironmentVariable("SALIX_GRAPHICS", "Missing");
        using SalixApplication headless = SalixDesktop.CreateBuilder().Build();
        Assert.AreEqual("Dummy", headless.PlatformName);
        Assert.AreEqual("Dummy", headless.GraphicsName);

        HostHarness harness = new();
        using SalixApplication custom = SalixDesktop.CreateBuilder()
            .UsePlatform(harness.Platform)
            .UseGraphics(harness.Graphics)
            .Build();
        Assert.AreEqual("FakePlatform", custom.PlatformName);
        Assert.AreEqual("FakeGraphics", custom.GraphicsName);
    }

    [TestMethod]
    [OSCondition(OperatingSystems.Windows | OperatingSystems.Linux)]
    public void Desktop_ChoosesNativeDefaultsAndHonorsGraphicsOverride()
    {
        Environment.SetEnvironmentVariable("SALIX_HEADLESS", null);
        Environment.SetEnvironmentVariable("SALIX_GRAPHICS", null);
        using SalixApplication standard = SalixDesktop.CreateBuilder().Build();
        Assert.AreEqual(OperatingSystem.IsWindows() ? "Win32" : "Linux", standard.PlatformName);
        Assert.AreEqual(OperatingSystem.IsWindows() ? "DirectX11" : "OpenGL33", standard.GraphicsName);

        Environment.SetEnvironmentVariable("SALIX_GRAPHICS", "opengl33");
        using SalixApplication openGL = SalixDesktop.CreateBuilder().Build();
        Assert.AreEqual(standard.PlatformName, openGL.PlatformName);
        Assert.AreEqual("OpenGL33", openGL.GraphicsName);
    }

    [TestMethod]
    [OSCondition(OperatingSystems.Windows | OperatingSystems.Linux)]
    public void Desktop_RejectsUnsupportedGraphicsInsteadOfFallingBack()
    {
        Environment.SetEnvironmentVariable("SALIX_HEADLESS", null);
        string name = OperatingSystem.IsLinux() ? "DirectX11" : "Missing";
        Environment.SetEnvironmentVariable("SALIX_GRAPHICS", name);
        SalixBackendException error = Assert.ThrowsExactly<SalixBackendException>(() => SalixDesktop.CreateBuilder());
        Assert.Contains(name, error.Message);
    }
}
