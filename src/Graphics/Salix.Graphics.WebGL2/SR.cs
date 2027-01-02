using System.Resources;

namespace Salix.Graphics.OpenGL;

internal static partial class SR
{
    private const string DisplayName = "WebGL 2";
    private static readonly ResourceManager ResourceManager = new("Salix.Graphics.WebGL2.Properties.Resources", typeof(SR).Assembly);

    internal static string ContextFeatureMissing => Format(nameof(ContextFeatureMissing), nameof(IBrowserCanvas), DisplayName);
    internal static string ContextCreationFailed => Format(nameof(ContextCreationFailed), DisplayName);
    internal static string WebGLInitializationFailed(string reason) => Format(nameof(WebGLInitializationFailed), reason);
    internal static string WebGLContextLost => Get(nameof(WebGLContextLost));
    internal static string WebGLDrawingBufferMismatch(int width, int height) => Format(nameof(WebGLDrawingBufferMismatch), width, height);
}
