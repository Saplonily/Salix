using System.Runtime.CompilerServices;

namespace Salix.IO;

/// <summary>Portable storage names and views.</summary>
public static partial class Storage
{
    internal const string TemporaryPrefix = ".salix-tmp-";

    /// <summary>Returns whether a single file or directory name is valid across storage backends.</summary>
    public static bool IsValidName(string? name) => IsValidName(name.AsSpan());

    private static bool IsValidName(ReadOnlySpan<char> name)
    {
        if (name.IsEmpty || name[^1] is '.' or ' ' || name.ContainsAny("/\\:*?\"<>|") ||
            name.StartsWith(TemporaryPrefix, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        foreach (char c in name)
        {
            if (char.IsControl(c))
            {
                return false;
            }
        }

        // DOS device names remain reserved even with an extension.
        int dot = name.IndexOf('.');
        ReadOnlySpan<char> stem = (dot < 0 ? name : name[..dot]).TrimEnd(' ');
        if (stem.Length == 4 && "123456789¹²³".Contains(stem[3]))
        {
            return !stem[..3].Equals("COM", StringComparison.OrdinalIgnoreCase) &&
                   !stem[..3].Equals("LPT", StringComparison.OrdinalIgnoreCase);
        }

        return !stem.Equals("CON", StringComparison.OrdinalIgnoreCase) &&
               !stem.Equals("PRN", StringComparison.OrdinalIgnoreCase) &&
               !stem.Equals("AUX", StringComparison.OrdinalIgnoreCase) &&
               !stem.Equals("NUL", StringComparison.OrdinalIgnoreCase);
    }

    internal static void ValidatePath(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        foreach (Range part in path.AsSpan().Split('/'))
        {
            if (!IsValidName(path.AsSpan(part)))
            {
                throw new ArgumentException(SR.InvalidStoragePath(path), nameof(path));
            }
        }
    }

    internal static ValueTask<bool> DeleteAsync(IStorage storage, string path, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return ValueTask.FromResult(storage.Delete(path));
    }

    internal static ValueTask<StorageEntry?> TryGetEntryAsync(IStorage storage, string path, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return ValueTask.FromResult<StorageEntry?>(storage.TryGetEntry(path, out StorageEntry entry) ? entry : null);
    }

    internal static async IAsyncEnumerable<StorageEntry> EnumerateAsync(IStorage storage, string directory,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        foreach (StorageEntry entry in storage.Enumerate(directory))
        {
            yield return entry;
            cancellationToken.ThrowIfCancellationRequested();
        }
    }
}
