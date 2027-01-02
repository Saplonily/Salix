using System.Resources;

namespace Salix.Audio;

internal static class SR
{
    private static readonly ResourceManager ResourceManager = new("Salix.Audio.Properties.Resources", typeof(SR).Assembly);

    internal static string StreamReentry => Get(nameof(StreamReentry));
    internal static string DifferentServer => Get(nameof(DifferentServer));
    internal static string MasterOwnedByServer => Get(nameof(MasterOwnedByServer));
    internal static string InvalidPackage => Get(nameof(InvalidPackage));
    internal static string InvalidStream => Get(nameof(InvalidStream));
    internal static string EmptyAudio => Get(nameof(EmptyAudio));
    internal static string EmptyCue => Get(nameof(EmptyCue));

    private static string Get(string name) => ResourceManager.GetString(name, null)
        ?? throw new MissingManifestResourceException($"Missing resource string '{name}'.");
}
