using System.Diagnostics.CodeAnalysis;
using System.Reflection;

namespace Salix.IO;

/// <summary>A blob source over manifest resources embedded in an already referenced assembly.</summary>
/// <remarks>Resource names are case-sensitive. Keys are appended verbatim to the prefix, with no path or namespace conversion.</remarks>
public sealed class EmbeddedResourceBlobSource : IBlobSource<string>
{
    private readonly Assembly _assembly;
    private readonly string _prefix;

    /// <summary>Creates a source for an assembly, with an optional literal prefix such as <c>Content/</c>.</summary>
    public EmbeddedResourceBlobSource(Assembly assembly, string prefix = "")
    {
        ArgumentNullException.ThrowIfNull(assembly);
        ArgumentNullException.ThrowIfNull(prefix);
        _assembly = assembly;
        _prefix = prefix;
    }

    /// <inheritdoc />
    public bool TryOpenRead(string key, [NotNullWhen(true)] out Stream? stream)
    {
        stream = _assembly.GetManifestResourceStream(GetName(key));
        return stream is not null;
    }

    /// <inheritdoc />
    public ValueTask<Stream?> TryOpenReadAsync(string key, CancellationToken cancellationToken = default)
        => BlobSource.TryOpenReadAsValueTask(this, key, cancellationToken);

    /// <inheritdoc />
    public bool Exists(string key) => BlobSource.ExistsViaOpen(this, key);

    /// <inheritdoc />
    public ValueTask<bool> ExistsAsync(string key, CancellationToken cancellationToken = default)
        => BlobSource.ExistsViaOpenAsync(this, key, cancellationToken);

    /// <inheritdoc />
    public byte[] ReadAllBytes(string key) => BlobSource.ReadAllBytesViaStream(this, key);

    /// <inheritdoc />
    public ValueTask<byte[]> ReadAllBytesAsync(string key, CancellationToken cancellationToken = default)
        => BlobSource.ReadAllBytesViaStreamAsync(this, key, cancellationToken);

    private string GetName(string key)
    {
        ArgumentException.ThrowIfNullOrEmpty(key);
        return _prefix + key;
    }
}
