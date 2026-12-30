using System.Diagnostics.CodeAnalysis;
using System.Reflection;

namespace Salix.Resource;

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
    public bool Exists(string key)
    {
        bool found = TryOpenRead(key, out Stream? stream);
        stream?.Dispose();
        return found;
    }

    /// <inheritdoc />
    public Stream OpenRead(string key)
        => _assembly.GetManifestResourceStream(GetName(key)) ?? throw new FileNotFoundException(SR.BlobNotFound(key), key);

    /// <inheritdoc />
    public byte[] ReadAllBytes(string key)
    {
        using Stream stream = OpenRead(key);
        using MemoryStream bytes = new();
        stream.CopyTo(bytes);
        return bytes.ToArray();
    }

    private string GetName(string key)
    {
        ArgumentException.ThrowIfNullOrEmpty(key);
        return _prefix + key;
    }
}
