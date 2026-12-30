using System.Runtime.InteropServices;

namespace Salix.Platform.Linux;

internal sealed class X11Runtime : IDisposable
{
    private static readonly object ThreadInitializationGate = new();
    private static bool _threadsInitialized;

    private int _ownerThreadId;
    private bool _disposed;

    internal nint Display { get; private set; }

    internal void Initialize()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (Display != 0)
        {
            return;
        }

        EnsureXlibThreadsInitialized();

        try
        {
            Display = X11.XOpenDisplay(0);
        }
        catch (Exception exception) when (exception is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException)
        {
            throw new SalixBackendException(SR.X11LibraryNotFound, exception);
        }

        if (Display == 0)
        {
            throw new SalixBackendException(SR.X11DisplayOpenFailed(Environment.GetEnvironmentVariable("DISPLAY") ?? string.Empty));
        }

        _ownerThreadId = Environment.CurrentManagedThreadId;
    }

    internal void EnsureMainThread()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (Display != 0 && _ownerThreadId != Environment.CurrentManagedThreadId)
        {
            throw new InvalidOperationException(SR.MainThreadRequired);
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        EnsureMainThread();
        _disposed = true;

        if (Display != 0)
        {
            X11.XCloseDisplay(Display);
            Display = 0;
            _ownerThreadId = 0;
        }
    }

    private static void EnsureXlibThreadsInitialized()
    {
        lock (ThreadInitializationGate)
        {
            if (_threadsInitialized)
            {
                return;
            }

            try
            {
                if (X11.XInitThreads() == 0)
                {
                    throw new SalixBackendException(SR.X11ThreadInitializationFailed);
                }
            }
            catch (Exception exception) when (exception is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException)
            {
                throw new SalixBackendException(SR.X11LibraryNotFound, exception);
            }

            _threadsInitialized = true;
        }
    }
}
