using System.Diagnostics.CodeAnalysis;
using Android.Content.Res;
using Salix.IO;

namespace Salix.Android;

/// <summary>Reads slash-separated keys from a borrowed Android asset manager. Streams need not be seekable.</summary>
public sealed class AndroidAssetBlobSource : IBlobSource<string>
{
    private readonly AssetManager _assets;
    private readonly string _prefix;

    public AndroidAssetBlobSource(AssetManager assets, string contentRoot = "Content")
    {
        ArgumentNullException.ThrowIfNull(assets);
        ArgumentNullException.ThrowIfNull(contentRoot);
        _assets = assets;
        _prefix = contentRoot.Length == 0 ? "" : contentRoot.TrimEnd('/') + "/";
    }

    /// <inheritdoc />
    public bool TryOpenRead(string key, [NotNullWhen(true)] out Stream? stream)
    {
        ArgumentException.ThrowIfNullOrEmpty(key);
        try
        {
            stream = _assets.Open(_prefix + key);
            return true;
        }
        catch (Exception error) when (error is FileNotFoundException or Java.IO.FileNotFoundException)
        {
            stream = null;
            return false;
        }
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
}
