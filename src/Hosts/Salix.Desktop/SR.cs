using System.Globalization;
using System.Resources;

namespace Salix;

internal static class SR
{
    private static readonly ResourceManager ResourceManager = new("Salix.Desktop.Properties.Resources", typeof(SR).Assembly);

    internal static string UnsupportedPlatform => Get(nameof(UnsupportedPlatform));
    internal static string InvalidApplicationId => Get(nameof(InvalidApplicationId));
    internal static string StorageUnavailable => Get(nameof(StorageUnavailable));

    internal static string UnsupportedGraphicsBackend(string name, string supported)
        => string.Format(CultureInfo.CurrentCulture, Get(nameof(UnsupportedGraphicsBackend)), name, supported);

    private static string Get(string key)
        => ResourceManager.GetString(key, null)
            ?? throw new MissingManifestResourceException($"Missing resource string '{key}'.");
}
