namespace Salix.Graphics.OpenGL;

internal static partial class SR
{
    internal static string TextureUnsupported(in TextureFormat format) => Format(nameof(TextureUnsupported), format, DisplayName);
    internal static string TextureDataIncomplete(long required, int supplied) => Format(nameof(TextureDataIncomplete), required, supplied);
    internal static string FloatBlendUnsupported => Get(nameof(FloatBlendUnsupported));
    internal static string LinearFilterUnsupported(DataFormat format) => Format(nameof(LinearFilterUnsupported), format);
    internal static string NativeOperationFailed(string operation, GLEnum error) => Format(nameof(NativeOperationFailed), operation, error, DisplayName);
}
