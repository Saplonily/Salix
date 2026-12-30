using System.Globalization;
using System.Resources;
using Miniaudio;

namespace Salix.Audio.MiniAudio;

internal static class SR
{
    private static readonly ResourceManager ResourceManager = new("Salix.Audio.MiniAudio.Properties.Resources", typeof(SR).Assembly);

    internal static string NativeError(ma_result result) => string.Format(CultureInfo.CurrentCulture, Get(nameof(NativeError)), result);
    internal static string OfflineOnly => Get(nameof(OfflineOnly));
    internal static string IncompleteFrame => Get(nameof(IncompleteFrame));
    internal static string StreamFailed => Get(nameof(StreamFailed));
    internal static string EmptyAudio => Get(nameof(EmptyAudio));

    private static string Get(string name) => ResourceManager.GetString(name, null)
        ?? throw new MissingManifestResourceException($"Missing resource string '{name}'.");
}
