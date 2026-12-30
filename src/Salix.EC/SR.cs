using System.Resources;

namespace Salix.EC;

internal static class SR
{
    private static readonly ResourceManager Resources = new("Salix.EC.Properties.Resources", typeof(SR).Assembly);

    internal static string AlreadyOwned => Get(nameof(AlreadyOwned));
    internal static string NotOwned => Get(nameof(NotOwned));
    internal static string SceneUnavailable => Get(nameof(SceneUnavailable));
    internal static string SceneNotRunning => Get(nameof(SceneNotRunning));
    internal static string SceneBusy => Get(nameof(SceneBusy));
    internal static string MutationForbidden => Get(nameof(MutationForbidden));

    private static string Get(string key) => Resources.GetString(key) ?? throw new MissingManifestResourceException();
}
