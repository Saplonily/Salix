using System.Globalization;
using System.Resources;

namespace Salix.Resource;

/// <summary>
/// The single entry point for all exception messages in this assembly, following the .NET SR convention: the text lives in
/// <c>Properties/Resources.resx</c> and the strongly typed accessors live here. Only English (neutral) resources exist today.
/// </summary>
internal static class SR
{
    private static readonly ResourceManager ResourceManager = new(
        "Salix.Resource.Properties.Resources",
        typeof(SR).Assembly);

    internal static string BlobNotFound(object key) => Format(nameof(BlobNotFound), key);

    internal static string BlobEscapesRoot(string path) => Format(nameof(BlobEscapesRoot), path);

    internal static string ShaderProgramInvalid => Get(nameof(ShaderProgramInvalid));

    internal static string ShaderFormatMissing(ShaderFormat format) => Format(nameof(ShaderFormatMissing), format);

    internal static string EmptyImageData => Get(nameof(EmptyImageData));

    internal static string ImageDecodeFailed(string reason) => Format(nameof(ImageDecodeFailed), reason);

    internal static string InvalidTextureLoadMode => Get(nameof(InvalidTextureLoadMode));

    internal static string PremultiplyFormatUnsupported => Get(nameof(PremultiplyFormatUnsupported));

    internal static string IncompleteRgbaPixel => Get(nameof(IncompleteRgbaPixel));

    internal static string AtlasRegionMissing(string name) => Format(nameof(AtlasRegionMissing), name);

    internal static string AtlasSidecarInvalid(string reason) => Format(nameof(AtlasSidecarInvalid), reason);

    private static string Get(string key)
        => ResourceManager.GetString(key, null)
            ?? throw new MissingManifestResourceException($"Missing resource string '{key}'.");

    private static string Format(string key, params object?[] arguments)
        => string.Format(CultureInfo.CurrentCulture, Get(key), arguments);
}
