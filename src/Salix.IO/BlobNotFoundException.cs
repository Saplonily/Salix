namespace Salix.IO;

/// <summary>Thrown when a blob source does not contain the requested key.</summary>
public sealed class BlobNotFoundException : IOException
{
    /// <summary>Creates an exception for a missing blob key.</summary>
    public BlobNotFoundException(object? key)
        : base(SR.BlobNotFound(key))
    {
        Key = key;
    }

    /// <summary>Gets the key that was not found.</summary>
    public object? Key { get; }
}
