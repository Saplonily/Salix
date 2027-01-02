using System.Resources;

namespace Salix.Graphics.OpenGL;

internal static partial class SR
{
    private const string DisplayName = "OpenGL ES 3.0";
    private static readonly ResourceManager ResourceManager = new(
        "Salix.Graphics.OpenGLES30.Properties.Resources",
        typeof(SR).Assembly);

    internal static string ContextFeatureMissing
        => Format(nameof(ContextFeatureMissing), nameof(IOpenGLESPlatformContext), DisplayName);

    internal static string ContextVersionUnsupported(string version) => Format(nameof(ContextVersionUnsupported), version);
    internal static string SurfaceEncodingMismatch(GLEnum expected, GLEnum actual) => Format(nameof(SurfaceEncodingMismatch), expected, actual);
    internal static string SurfaceMultisampled => Get(nameof(SurfaceMultisampled));
}
