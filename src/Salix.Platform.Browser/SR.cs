using System.Globalization;
using System.Resources;

namespace Salix.Platform.Browser;

internal static class SR
{
    private static readonly ResourceManager Resources = new("Salix.Platform.Browser.Properties.Resources", typeof(SR).Assembly);

    internal static string InitializeRequired => Get(nameof(InitializeRequired));
    internal static string SingleWindowOnly => Get(nameof(SingleWindowOnly));
    internal static string CanvasRequired(string id) => string.Format(CultureInfo.CurrentCulture, Get(nameof(CanvasRequired)), id);
    internal static string AttachFailed(string id, string reason) => string.Format(CultureInfo.CurrentCulture, Get(nameof(AttachFailed)), id, reason);

    private static string Get(string key) => Resources.GetString(key) ?? throw new MissingManifestResourceException(key);
}
