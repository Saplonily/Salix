using System.Globalization;
using System.Resources;

namespace Salix.Platform.Android;

internal static class SR
{
    private static readonly ResourceManager Resources = new("Salix.Platform.Android.Properties.Resources", typeof(SR).Assembly);

    internal static string InitializeRequired => Get(nameof(InitializeRequired));
    internal static string SingleWindowOnly => Get(nameof(SingleWindowOnly));
    internal static string WindowRequired => Get(nameof(WindowRequired));
    internal static string SrgbUnavailable => Get(nameof(SrgbUnavailable));
    internal static string EglFailed(string operation, int error) => string.Format(CultureInfo.CurrentCulture, Get(nameof(EglFailed)), operation, error);
    internal static string NoConfig(int depth, int stencil) => string.Format(CultureInfo.CurrentCulture, Get(nameof(NoConfig)), depth, stencil);

    private static string Get(string key) => Resources.GetString(key) ?? throw new MissingManifestResourceException(key);
}
