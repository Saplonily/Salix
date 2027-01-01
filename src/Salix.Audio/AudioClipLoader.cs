using Salix.IO;
using Salix.Resource;

namespace Salix.Audio;

public static class AudioContentExtensions
{
    /// <summary>Registers packaged clips using extensionless logical keys. The source and server are borrowed.</summary>
    public static ContentConfiguration<string> UseAudio(this ContentConfiguration<string> config,
        AudioServer audio, IBlobSource<string> source)
    {
        ArgumentNullException.ThrowIfNull(config);
        return config.AddLoader(source.MapKeys(static (string key) => key + ".audio"), new AudioClipLoader(audio).Load);
    }
}

public sealed class AudioClipLoader
{
    private readonly AudioServer _audio;

    public AudioClipLoader(AudioServer audio)
    {
        ArgumentNullException.ThrowIfNull(audio);
        _audio = audio;
    }

    public AudioClip Load<TKey>(TKey key, IBlobSource<TKey> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        using Stream input = source.OpenRead(key);
        var header = ReadHeader(input);
        if (header.Mode == AudioLoadMode.Decoded)
        {
            return _audio.CreateDecodedClip(input);
        }
        if (header.Mode == AudioLoadMode.Compressed)
        {
            return _audio.CreateCompressedClip(input);
        }

        AudioClip.ValidateStream(input);
        return _audio.CreateStreamingClip(() =>
        {
            Stream stream = source.OpenRead(key);
            try
            {
                if (ReadHeader(stream) != header)
                {
                    throw new InvalidDataException(SR.InvalidPackage);
                }
                return stream;
            }
            catch
            {
                stream.Dispose();
                throw;
            }
        });
    }

    private static (AudioLoadMode Mode, byte Codec) ReadHeader(Stream stream)
    {
        Span<byte> header = stackalloc byte[8];
        if (stream.ReadAtLeast(header, header.Length, throwOnEndOfStream: false) != header.Length ||
            !header[..4].SequenceEqual("SLAU"u8) || header[4] != 1 || header[5] > 2 ||
            header[6] is < 1 or > 3 || header[7] != 0)
        {
            throw new InvalidDataException(SR.InvalidPackage);
        }
        return ((AudioLoadMode)header[5], header[6]);
    }
}
