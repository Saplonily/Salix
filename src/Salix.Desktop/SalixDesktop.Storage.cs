using Salix.IO;

namespace Salix;

public static partial class SalixDesktop
{
    /// <summary>Creates persistent per-user storage for a stable, single-component application name.</summary>
    public static IStorage CreateUserStorage(string applicationId) => CreateStorage(applicationId, cache: false);

    /// <summary>Creates per-user cache storage for data that can be regenerated.</summary>
    public static IStorage CreateCacheStorage(string applicationId) => CreateStorage(applicationId, cache: true);

    private static IStorage CreateStorage(string applicationId, bool cache)
    {
        ArgumentNullException.ThrowIfNull(applicationId);
        if (!Storage.IsValidName(applicationId))
        {
            throw new ArgumentException(SR.InvalidApplicationId, nameof(applicationId));
        }

        if (OperatingSystem.IsWindows())
        {
            string local = SpecialFolder(Environment.SpecialFolder.LocalApplicationData);
            return new FileSystemStorage(Path.Combine(local, applicationId, cache ? "Cache" : "Data"));
        }

        if (OperatingSystem.IsLinux())
        {
            string? root = Environment.GetEnvironmentVariable(cache ? "XDG_CACHE_HOME" : "XDG_DATA_HOME");
            if (string.IsNullOrEmpty(root) || !Path.IsPathFullyQualified(root))
            {
                string home = SpecialFolder(Environment.SpecialFolder.UserProfile);
                root = cache ? Path.Combine(home, ".cache") : Path.Combine(home, ".local", "share");
            }
            return new FileSystemStorage(Path.Combine(root, applicationId));
        }

        throw new PlatformNotSupportedException(SR.UnsupportedPlatform);
    }

    private static string SpecialFolder(Environment.SpecialFolder folder)
    {
        string path = Environment.GetFolderPath(folder, Environment.SpecialFolderOption.DoNotVerify);
        return path.Length != 0 ? path : throw new IOException(SR.StorageUnavailable);
    }
}
