using System.Resources;

namespace Salix.Android;

internal static class SR
{
    private static readonly ResourceManager Resources = new("Salix.Android.Properties.Resources", typeof(SR).Assembly);

    internal static string GameThreadStopped => Get(nameof(GameThreadStopped));
    internal static string UiThreadRequired => Get(nameof(UiThreadRequired));
    internal static string StorageUnavailable => Get(nameof(StorageUnavailable));

    private static string Get(string key) => Resources.GetString(key) ?? throw new MissingManifestResourceException(key);
}
