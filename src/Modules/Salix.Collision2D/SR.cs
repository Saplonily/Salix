using System.Resources;

namespace Salix.Collision;

internal static class SR
{
    private static readonly ResourceManager Resources = new("Salix.Collision.Properties.Resources", typeof(SR).Assembly);

    internal static string NonFinite => Get(nameof(NonFinite));
    internal static string NegativeSize => Get(nameof(NegativeSize));
    internal static string WrongShape => Get(nameof(WrongShape));

    private static string Get(string key) => Resources.GetString(key) ?? throw new MissingManifestResourceException();
}
