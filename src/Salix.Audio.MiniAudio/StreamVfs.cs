using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Miniaudio;
using static Miniaudio.ma_result;

namespace Salix.Audio.MiniAudio;

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct StreamVfs
{
    // miniaudio treats the VFS address as a pointer to its callback table.
    private readonly ma_vfs_callbacks _callbacks;
    internal nint PendingFile;

    public StreamVfs()
    {
        _callbacks = new ma_vfs_callbacks
        {
            onOpen = &Open,
            onClose = &Close,
            onRead = &Read,
            onSeek = &Seek,
            onTell = &Tell,
            onInfo = &Info
        };
    }

    internal sealed class File
    {
        internal readonly Stream Stream;
        internal readonly long Origin;
        internal readonly long Length;
        private Exception? _error;

        internal TaskCompletionSource Ready { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal Exception? Error => Volatile.Read(ref _error);

        internal File(Stream stream)
        {
            Stream = stream;
            Origin = stream.Position;
            Length = stream.Length - Origin;
        }

        internal ma_result Fail(Exception error)
        {
            Interlocked.CompareExchange(ref _error, error, null);
            return MA_IO_ERROR;
        }
    }

    private static File Resolve(void* file) => (File)GCHandle.FromIntPtr((nint)file).Target!;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static ma_result Open(void* vfs, sbyte* path, uint mode, void** file)
    {
        if (mode != (uint)ma_open_mode_flags.MA_OPEN_MODE_READ)
        {
            return MA_ACCESS_DENIED;
        }
        *file = (void*)Interlocked.Exchange(ref ((StreamVfs*)vfs)->PendingFile, 0);
        return *file is null ? MA_DOES_NOT_EXIST : MA_SUCCESS;
    }

    // The voice owns the handle and stream until the decoder jobs have drained.
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static ma_result Close(void* vfs, void* file) => MA_SUCCESS;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static ma_result Read(void* vfs, void* file, void* destination, nuint size, nuint* bytesRead)
    {
        File input = Resolve(file);
        try
        {
            int count = (int)Math.Min(size, int.MaxValue);
            *bytesRead = (nuint)input.Stream.ReadAtLeast(new Span<byte>(destination, count), count, throwOnEndOfStream: false);
            return MA_SUCCESS;
        }
        catch (Exception error)
        {
            *bytesRead = 0;
            return input.Fail(error);
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static ma_result Seek(void* vfs, void* file, long offset, ma_seek_origin origin)
    {
        File input = Resolve(file);
        try
        {
            long start = origin switch
            {
                ma_seek_origin.ma_seek_origin_start => 0,
                ma_seek_origin.ma_seek_origin_current => input.Stream.Position - input.Origin,
                ma_seek_origin.ma_seek_origin_end => input.Length,
                _ => throw new ArgumentOutOfRangeException(nameof(origin))
            };
            long target = checked(start + offset);
            if (target < 0 || target > input.Length)
            {
                return MA_BAD_SEEK;
            }
            input.Stream.Position = input.Origin + target;
            return MA_SUCCESS;
        }
        catch (Exception error)
        {
            return input.Fail(error);
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static ma_result Tell(void* vfs, void* file, long* cursor)
    {
        File input = Resolve(file);
        try
        {
            *cursor = input.Stream.Position - input.Origin;
            return MA_SUCCESS;
        }
        catch (Exception error)
        {
            return input.Fail(error);
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static ma_result Info(void* vfs, void* file, ma_file_info* info)
    {
        info->sizeInBytes = (ulong)Resolve(file).Length;
        return MA_SUCCESS;
    }
}
