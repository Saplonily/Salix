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
    internal static string TextureUnsupported(in TextureFormat format) => Format(nameof(TextureUnsupported), format);
    internal static string TextureDataIncomplete(long required, int supplied) => Format(nameof(TextureDataIncomplete), required, supplied);
    internal static string FloatBlendUnsupported => Get(nameof(FloatBlendUnsupported));
    internal static string LinearFilterUnsupported(DataFormat format) => Format(nameof(LinearFilterUnsupported), format);
    internal static string NativeOperationFailed(string operation, GLEnum error) => Format(nameof(NativeOperationFailed), operation, error);
}
