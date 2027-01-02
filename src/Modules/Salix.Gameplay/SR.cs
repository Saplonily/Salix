using System.Resources;

namespace Salix.Gameplay;

internal static class SR
{
    private static readonly ResourceManager Resources = new("Salix.Gameplay.Properties.Resources", typeof(SR).Assembly);

    internal static string DurationRequired => Resources.GetString(nameof(DurationRequired)) ?? throw new MissingManifestResourceException();
}
