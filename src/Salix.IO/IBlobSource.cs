using System.Diagnostics.CodeAnalysis;

namespace Salix.IO;

/// <summary>A blob source that also supports synchronous reads.</summary>
public interface IBlobSource<in TKey> : IAsyncBlobSource<TKey>
{
    /// <summary>Opens a caller-owned stream. Only a missing blob returns false with a null stream. Other failures propagate.</summary>
    bool TryOpenRead(TKey key, [NotNullWhen(true)] out Stream? stream);

    /// <summary>Returns false only for a missing blob. A successful check does not guarantee a subsequent open will succeed.</summary>
    bool Exists(TKey key);

    /// <summary>Reads the whole blob into a byte array or throws <see cref="BlobNotFoundException"/> if it is missing.</summary>
    byte[] ReadAllBytes(TKey key);
}
