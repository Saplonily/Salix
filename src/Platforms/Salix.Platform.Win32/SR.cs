using System.Globalization;
using System.Resources;

namespace Salix.Platform.Win32;

/// <summary>
/// The single entry point for all exception messages in this assembly, following the .NET SR convention: the text lives in
/// <c>Properties/Resources.resx</c> and the strongly typed accessors live here. Only English (neutral) resources exist today.
/// </summary>
internal static class SR
{
    private static readonly ResourceManager ResourceManager = new(
        "Salix.Platform.Win32.Properties.Resources",
        typeof(SR).Assembly);

    internal static string ModuleHandleFailed(int win32Error)
        => Format(nameof(ModuleHandleFailed), win32Error);

    internal static string WindowClassRegistrationFailed(int win32Error)
        => Format(nameof(WindowClassRegistrationFailed), win32Error);

    internal static string WindowCreationFailed(int win32Error)
        => Format(nameof(WindowCreationFailed), win32Error);

    internal static string SetTitleFailed(int win32Error)
        => Format(nameof(SetTitleFailed), win32Error);

    internal static string CursorCaptureFailed(int win32Error)
        => Format(nameof(CursorCaptureFailed), win32Error);

    internal static string InitializeRequired => Get(nameof(InitializeRequired));

    internal static string SingleWindowOnly => Get(nameof(SingleWindowOnly));

    private static string Get(string key)
        => ResourceManager.GetString(key, null)
            ?? throw new MissingManifestResourceException($"Missing resource string '{key}'.");

    private static string Format(string key, params object?[] arguments)
        => string.Format(CultureInfo.CurrentCulture, Get(key), arguments);
}
