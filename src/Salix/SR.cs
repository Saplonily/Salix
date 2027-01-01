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
    internal static string GameNotBound => Get(nameof(GameNotBound));
    internal static string GameAlreadyBound => Get(nameof(GameAlreadyBound));
    internal static string ApplicationAlreadyStarted => Get(nameof(ApplicationAlreadyStarted));
    internal static string ApplicationNotStarted => Get(nameof(ApplicationNotStarted));
    internal static string InvalidSessionAccess => Get(nameof(InvalidSessionAccess));
    internal static string CrossThreadSend => Get(nameof(CrossThreadSend));
    internal static string InvalidFrameDelta => Get(nameof(InvalidFrameDelta));
    internal static string InvalidFixedUpdateRate => Get(nameof(InvalidFixedUpdateRate));
    internal static string InvalidTargetFrameRate => Get(nameof(InvalidTargetFrameRate));
    internal static string InvalidUnfocusedFrameRate => Get(nameof(InvalidUnfocusedFrameRate));
    internal static string ResourceDeviceMismatch => Get(nameof(ResourceDeviceMismatch));
    internal static string ShaderCodeInvalid => Get(nameof(ShaderCodeInvalid));
    internal static string ShaderBindingsInvalid => Get(nameof(ShaderBindingsInvalid));
    internal static string ShaderFormatMismatch(ShaderFormat required, ShaderFormat actual)
        => string.Format(Get(nameof(ShaderFormatMismatch)), required, actual);
    internal static string FramebufferAttachmentRequired => Get(nameof(FramebufferAttachmentRequired));
    internal static string IndependentBlendUnsupported => Get(nameof(IndependentBlendUnsupported));
    internal static string IndexOffsetInvalid => Get(nameof(IndexOffsetInvalid));
    internal static string IndexWindowInvalid => Get(nameof(IndexWindowInvalid));
    internal static string TextureTypeMismatch => Get(nameof(TextureTypeMismatch));
    internal static string InvalidHtmlColor => Get(nameof(InvalidHtmlColor));
    internal static string InvalidHexColor => Get(nameof(InvalidHexColor));

    private static string Get(string key)
        => ResourceManager.GetString(key, null)
            ?? throw new MissingManifestResourceException($"Missing resource string '{key}'.");
}
