using System.Resources;

namespace Salix.Graphics.OpenGL;

internal static partial class SR
{
    private const string DisplayName = "OpenGL 3.3";
    private static readonly ResourceManager ResourceManager = new(
        "Salix.Graphics.OpenGL33.Properties.Resources",
        typeof(SR).Assembly);

    internal static string ContextFeatureMissing
        => Format(nameof(ContextFeatureMissing), nameof(IOpenGLPlatformContext), DisplayName);

    internal static string ContextCreationFailed
        => Format(nameof(ContextCreationFailed), "OpenGL 3.3 Core Profile");
}
