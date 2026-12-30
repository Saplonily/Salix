using System.Globalization;
using System.Resources;

namespace Salix.Platform.Linux;

internal static class SR
{
    private static readonly ResourceManager ResourceManager = new(
        "Salix.Platform.Linux.Properties.Resources",
        typeof(SR).Assembly);

    internal static string X11LibraryNotFound => Get(nameof(X11LibraryNotFound));

    internal static string X11DisplayOpenFailed(string display)
        => Format(nameof(X11DisplayOpenFailed), display);

    internal static string X11ThreadInitializationFailed => Get(nameof(X11ThreadInitializationFailed));

    internal static string InitializeRequired => Get(nameof(InitializeRequired));

    internal static string SingleWindowOnly => Get(nameof(SingleWindowOnly));

    internal static string NativeWindowNotCreated => Get(nameof(NativeWindowNotCreated));

    internal static string WindowCreationFailed => Get(nameof(WindowCreationFailed));

    internal static string MakeCurrentFailed => Get(nameof(MakeCurrentFailed));

    internal static string ContextVersionMismatch(string actualVersion, int requestedMajor, int requestedMinor)
        => Format(nameof(ContextVersionMismatch), actualVersion, requestedMajor, requestedMinor);

    internal static string CoreProfileUnavailable => Get(nameof(CoreProfileUnavailable));

    internal static string DebugContextUnavailable => Get(nameof(DebugContextUnavailable));

    internal static string MainThreadRequired => Get(nameof(MainThreadRequired));

    internal static string ContextNotInitialized => Get(nameof(ContextNotInitialized));

    internal static string ContextNotCurrent => Get(nameof(ContextNotCurrent));

    internal static string CursorCaptureFailed(int result)
        => Format(nameof(CursorCaptureFailed), result);

    internal static string CursorCreationFailed => Get(nameof(CursorCreationFailed));

    private static string Get(string key)
        => ResourceManager.GetString(key, null)
            ?? throw new MissingManifestResourceException($"Missing resource string '{key}'.");

    private static string Format(string key, params object?[] arguments)
        => string.Format(CultureInfo.CurrentCulture, Get(key), arguments);
}
