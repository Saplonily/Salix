using System.Runtime.InteropServices;
using Miniaudio;
using static Salix.Audio.MiniAudio.MiniAudioBackend;

namespace Salix.Audio.MiniAudio;

internal sealed unsafe class MiniAudioClip : IAudioClipBackend
{
    private readonly uint _sampleRate;
    private readonly uint _channels;
    private readonly ulong _frames;
    private readonly nuint _encodedSize;
    private void* _data;

    internal MiniAudioClip(Stream source, AudioLoadMode mode, uint sampleRate)
    {
        _sampleRate = sampleRate;
        using MemoryStream bytes = new();
        source.CopyTo(bytes);
        if (bytes.Length == 0)
        {
            throw new InvalidDataException(SR.EmptyAudio);
        }
        var payload = bytes.GetBuffer().AsSpan(0, (int)bytes.Length);
        fixed (byte* data = payload)
        {
            switch (mode)
            {
            case AudioLoadMode.Decoded:
                var config = ma.decoder_config_init(ma_format.ma_format_f32, 0, sampleRate);
                ulong frames;
                void* pcm;
                Check(ma.decode_memory(data, (nuint)payload.Length, &config, &frames, &pcm));
                _data = pcm;
                _channels = config.channels;
                _frames = frames;
                break;
            case AudioLoadMode.Compressed:
                _encodedSize = (nuint)payload.Length;
                _data = ma.malloc(_encodedSize, null);
                if (_data is null)
                {
                    throw new OutOfMemoryException();
                }
                NativeMemory.Copy(data, _data, _encodedSize);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(mode));
            }
        }
    }

    internal IVoiceSource CreateSource() => _channels == 0 ? new Decoder(this) : new Buffer(this);

    public void Dispose()
    {
        ma.free(_data, null);
        _data = null;
    }

    private sealed class Buffer : IVoiceSource
    {
        private readonly ma_audio_buffer_ref* _buffer;

        internal Buffer(MiniAudioClip clip)
        {
            _buffer = (ma_audio_buffer_ref*)NativeMemory.Alloc((nuint)sizeof(ma_audio_buffer_ref));
            try
            {
                Check(ma.audio_buffer_ref_init(ma_format.ma_format_f32, clip._channels, clip._data, clip._frames, _buffer));
                _buffer->sampleRate = clip._sampleRate;
            }
            catch
            {
                NativeMemory.Free(_buffer);
                throw;
            }
        }

        public void* Pointer => _buffer;

        public void Dispose()
        {
            ma.audio_buffer_ref_uninit(_buffer);
            NativeMemory.Free(_buffer);
        }
    }

    private sealed class Decoder : IVoiceSource
    {
        private readonly ma_decoder* _decoder;

        internal Decoder(MiniAudioClip clip)
        {
            _decoder = (ma_decoder*)NativeMemory.Alloc((nuint)sizeof(ma_decoder));
            try
            {
                var config = ma.decoder_config_init(ma_format.ma_format_f32, 0, clip._sampleRate);
                Check(ma.decoder_init_memory(clip._data, clip._encodedSize, &config, _decoder));
            }
            catch
            {
                NativeMemory.Free(_decoder);
                throw;
            }
        }

        public void* Pointer => _decoder;

        public void Dispose()
        {
            ma.decoder_uninit(_decoder);
            NativeMemory.Free(_decoder);
        }
    }
}
