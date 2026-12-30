using System.Resources;

namespace Salix;

/// <summary>
/// The single entry point for all exception messages in this assembly, following the .NET SR convention: the text lives in
/// <c>Properties/Resources.resx</c> and the strongly typed accessors live here. Only English (neutral) resources exist today.
/// </summary>
internal static class SR
{
    private static readonly ResourceManager ResourceManager = new(
        "Salix.Properties.Resources",
        typeof(SR).Assembly);

    internal static string ExplicitBackendsRequired => Get(nameof(ExplicitBackendsRequired));
    internal static string ResourceDeviceMismatch => Get(nameof(ResourceDeviceMismatch));
    internal static string FramebufferAttachmentRequired => Get(nameof(FramebufferAttachmentRequired));
    internal static string IndexOffsetInvalid => Get(nameof(IndexOffsetInvalid));
    internal static string IndexWindowInvalid => Get(nameof(IndexWindowInvalid));
    internal static string TextureTypeMismatch => Get(nameof(TextureTypeMismatch));

    private static string Get(string key)
        => ResourceManager.GetString(key, null)
            ?? throw new MissingManifestResourceException($"Missing resource string '{key}'.");
}
