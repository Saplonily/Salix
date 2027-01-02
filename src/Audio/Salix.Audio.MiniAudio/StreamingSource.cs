using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Miniaudio;
using static Miniaudio.ma_resource_manager_data_source_flags;
using static Salix.Audio.MiniAudio.MiniAudioBackend;

namespace Salix.Audio.MiniAudio;

internal sealed unsafe class StreamingSource : IVoiceSource
{
    [StructLayout(LayoutKind.Sequential)]
    private struct State
    {
        internal ma_async_notification_callbacks Init;
        internal GCHandle File;
        internal ma_resource_manager_data_stream Source;
    }

    private readonly State* _state;
    private readonly StreamVfs.File _file;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void Initialized(void* notification)
    {
        var file = (StreamVfs.File)((State*)notification)->File.Target!;
        file.Ready.TrySetResult();
    }

    internal StreamingSource(ma_engine* engine, StreamVfs* vfs, Stream stream, bool loop)
    {
        _file = new StreamVfs.File(stream);
        _state = (State*)NativeMemory.AllocZeroed((nuint)sizeof(State));
        bool queued = false;
        try
        {
            _state->File = GCHandle.Alloc(_file);
            _state->Init.onSignal = &Initialized;
            var notifications = ma.resource_manager_pipeline_notifications_init();
            notifications.init.pNotification = &_state->Init;
            var flags = MA_RESOURCE_MANAGER_DATA_SOURCE_FLAG_ASYNC | MA_RESOURCE_MANAGER_DATA_SOURCE_FLAG_UNKNOWN_LENGTH;
            if (loop)
            {
                flags |= MA_RESOURCE_MANAGER_DATA_SOURCE_FLAG_LOOPING;
            }

            // Only the native initialization job opens a file. The owner waits before submitting another open.
            Interlocked.Exchange(ref vfs->PendingFile, GCHandle.ToIntPtr(_state->File));
            try
            {
                fixed (byte* path = "stream"u8)
                {
                    Check(ma.resource_manager_data_stream_init(ma.engine_get_resource_manager(engine),
                        (sbyte*)path, (uint)flags, &notifications, &_state->Source));
                }
                queued = true;
                _file.Ready.Task.GetAwaiter().GetResult();
            }
            finally
            {
                Interlocked.Exchange(ref vfs->PendingFile, 0);
            }
            if (Error is Exception failure)
            {
                throw failure;
            }
            Check(ma.resource_manager_data_stream_result(&_state->Source));
        }
        catch
        {
            Release(queued);
            throw;
        }
    }

    public void* Pointer => &_state->Source;
    public Exception? Error => _file.Error is Exception cause ? new IOException(SR.StreamFailed, cause) : null;

    public void Dispose()
    {
        Release(queued: true);
        _file.Stream.Dispose();
    }

    private void Release(bool queued)
    {
        if (queued)
        {
            // This also drains failed initialization, pending seeks and in-flight page reads.
            ma.resource_manager_data_stream_uninit(&_state->Source);
        }
        if (_state->File.IsAllocated)
        {
            _state->File.Free();
        }
        NativeMemory.Free(_state);
    }
}
