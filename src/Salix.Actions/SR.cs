using System.Resources;

namespace Salix.Actions;

internal static class SR
{
    private static readonly ResourceManager Resources = new("Salix.Actions.Properties.Resources", typeof(SR).Assembly);

    internal static string AlreadyRegistered => Get(nameof(AlreadyRegistered));
    internal static string InvalidBindings => Get(nameof(InvalidBindings));
    internal static string PointerProcessing => Get(nameof(PointerProcessing));
    internal static string PointerWindowProcessed => Get(nameof(PointerWindowProcessed));
    internal static string PointerCursorExpired => Get(nameof(PointerCursorExpired));
    internal static string PointerPressExpired => Get(nameof(PointerPressExpired));
    internal static string ShortcutRequiresModifier => Get(nameof(ShortcutRequiresModifier));

    private static string Get(string key) => Resources.GetString(key) ?? throw new MissingManifestResourceException();
}
