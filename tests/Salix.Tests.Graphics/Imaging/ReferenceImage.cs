namespace Salix.Tests.Graphics;

/// <summary>
/// Owns the reference images under <c>tests/Salix.Tests.Graphics/Reference</c>. A single reference serves every
/// graphics backend: the backends are expected to differ slightly, so the comparison tolerates a per-channel delta and a
/// share of differing pixels. When a render falls outside those bounds the captured frame and a diff image are written
/// to <c>artifacts/visual</c>.
/// </summary>
internal static class ReferenceImage
{
    public const string UpdateVariableName = "SALIX_UPDATE_REFERENCE";

    /// <summary>Backend whose output is committed as the reference. Setting the update variable re-captures with it.</summary>
    public const string CapturingBackend = "DirectX11";

    private const string RepositoryRootMarker = "Salix.slnx";

    public static string RepositoryRoot { get; } = FindRepositoryRoot();

    public static bool IsUpdateRequested => Environment.GetEnvironmentVariable(UpdateVariableName) == "1";

    public static string PathFor(string name)
        => Path.Combine(RepositoryRoot, "tests", "Salix.Tests.Graphics", "Reference", name + ".png");

    public static void AssertMatches(string backendName, string name, RenderedImage actual, int channelTolerance,
        double allowedDifferenceRatio)
    {
        string path = PathFor(name);
        string regeneration = $"re-run on Windows with {UpdateVariableName}=1 to capture it using {CapturingBackend}";

        if (IsUpdateRequested)
        {
            if (backendName != CapturingBackend)
            {
                Assert.Inconclusive($"Reference images are captured by the {CapturingBackend} run while {UpdateVariableName}=1.");
            }

            actual.Save(path);
            Console.WriteLine($"Updated reference image {path} ({actual.Width}x{actual.Height}).");
            return;
        }

        if (!File.Exists(path))
        {
            Assert.Fail(
                $"The reference image '{path}' does not exist. To create it, {regeneration}, then review the image before committing it.");
        }

        RenderedImage expected = RenderedImage.Load(path);

        if (expected.Width != actual.Width || expected.Height != actual.Height)
        {
            Assert.Fail(
                $"The reference image '{path}' is {expected.Width}x{expected.Height} but the render is {actual.Width}x{actual.Height}. " +
                $"Rendering must happen at a fixed client size; if the size change is intended, {regeneration}.");
        }

        ImageDifference difference = ImageComparison.Compare(expected, actual, channelTolerance);
        if (difference.DifferenceRatio <= allowedDifferenceRatio)
        {
            return;
        }

        string artifactDirectory = Path.Combine(RepositoryRoot, "artifacts", "visual", backendName);
        string actualPath = Path.Combine(artifactDirectory, name + ".actual.png");
        string diffPath = Path.Combine(artifactDirectory, name + ".diff.png");

        actual.Save(actualPath);
        difference.DiffImage.Save(diffPath);

        Assert.Fail(
            $"{backendName} output differs from '{path}': {difference.DifferingPixels} of {difference.TotalPixels} pixels " +
            $"({difference.DifferenceRatio:P2}) differ by more than {channelTolerance}/255 (max channel difference {difference.MaxChannelDifference}, mean {difference.MeanChannelDifference:F2}). " +
            $"Captured: {actualPath}; diff: {diffPath}. If the new output is correct, {regeneration}.");
    }

    private static string FindRepositoryRoot()
    {
        for (DirectoryInfo? directory = new(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, RepositoryRootMarker)))
            {
                return directory.FullName;
            }
        }

        throw new DirectoryNotFoundException($"No '{RepositoryRootMarker}' was found above '{AppContext.BaseDirectory}'.");
    }
}
