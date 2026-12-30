using System.Globalization;
using System.Resources;

namespace Salix.Resource;

internal static class SR
{
    private static readonly ResourceManager ResourceManager = new("Salix.Resource.Properties.Resources", typeof(SR).Assembly);

    internal static string BlobNotFound(object? key) => Format(nameof(BlobNotFound), key);
    internal static string ConfigurationClosed => Get(nameof(ConfigurationClosed));
    internal static string LoaderAlreadyRegistered(Type type) => Format(nameof(LoaderAlreadyRegistered), type);
    internal static string LoaderNotRegistered(Type type) => Format(nameof(LoaderNotRegistered), type);
    internal static string ResourceTypeMismatch(object key, Type loaded, Type requested)
        => Format(nameof(ResourceTypeMismatch), key, loaded, requested);
    internal static string RecursiveLoad(object key) => Format(nameof(RecursiveLoad), key);
    internal static string DisposeDuringLoad => Get(nameof(DisposeDuringLoad));

    private static string Get(string key) => ResourceManager.GetString(key, null)
        ?? throw new MissingManifestResourceException($"Missing resource string '{key}'.");

    private static string Format(string key, params object?[] arguments)
        => string.Format(CultureInfo.CurrentCulture, Get(key), arguments);
}
