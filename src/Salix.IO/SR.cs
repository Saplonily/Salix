using System.Globalization;
using System.Resources;

namespace Salix.IO;

internal static class SR
{
    private static readonly ResourceManager Resources = new("Salix.IO.Properties.Resources", typeof(SR).Assembly);

    internal static string BlobNotFound(object? key) => Format(nameof(BlobNotFound), key);
    internal static string BlobEscapesRoot(string path) => Format(nameof(BlobEscapesRoot), path);
    internal static string InvalidStoragePath(string path) => Format(nameof(InvalidStoragePath), path);
    internal static string StoragePathConflict(string path) => Format(nameof(StoragePathConflict), path);
    internal static string StorageLink(string path) => Format(nameof(StorageLink), path);

    private static string Format(string key, object? argument)
        => string.Format(CultureInfo.CurrentCulture, Resources.GetString(key) ?? throw new MissingManifestResourceException(key), argument);
}
