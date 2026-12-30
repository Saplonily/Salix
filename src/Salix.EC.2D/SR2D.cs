using System.Resources;

namespace Salix.EC;

internal static class SR2D
{
    private static readonly ResourceManager Resources = new("Salix.EC.Properties.Resources", typeof(SR2D).Assembly);

    internal static string ColliderOwner => Resources.GetString(nameof(ColliderOwner)) ?? throw new MissingManifestResourceException();
}
