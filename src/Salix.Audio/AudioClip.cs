namespace Salix.Audio;

/// <summary>Reusable resident audio or a factory for independent playback streams.</summary>
public sealed class AudioClip : IDisposable
{
    private Func<Stream>? _openRead;

    internal AudioClip(AudioServer server, AudioLoadMode mode, IAudioClipBackend? backend, Func<Stream>? openRead)
    {
        Server = server;
        LoadMode = mode;
        Backend = backend;
        _openRead = openRead;
    }

    public AudioLoadMode LoadMode { get; }
    public bool IsDisposed { get; private set; }
    internal AudioServer Server { get; }
    internal IAudioClipBackend? Backend { get; }

    internal Stream OpenRead()
    {
        Stream stream = _openRead!();
        ArgumentNullException.ThrowIfNull(stream);
        try
        {
            ValidateStream(stream);
            return stream;
        }
        catch
        {
            stream.Dispose();
            throw;
        }
    }

    internal static void ValidateStream(Stream source)
    {
        if (!source.CanRead || !source.CanSeek)
        {
            throw new NotSupportedException(SR.InvalidStream);
        }
        if (source.Position >= source.Length)
        {
            throw new InvalidDataException(SR.EmptyAudio);
        }
    }

    public void Dispose()
    {
        if (IsDisposed)
        {
            return;
        }
        Server.CheckReentry();
        IsDisposed = true;
        _openRead = null;
        Server.Release(this);
    }
}
