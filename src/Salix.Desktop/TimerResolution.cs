using System.Runtime.InteropServices;

namespace Salix;

/// <summary>Temporarily raises the system timer resolution on Windows so the software frame limiter can sleep at roughly 1 ms granularity.</summary>
internal static partial class TimerResolution
{
    [LibraryImport("winmm.dll", EntryPoint = "timeBeginPeriod")]
    private static partial uint TimeBeginPeriod(uint period);

    [LibraryImport("winmm.dll", EntryPoint = "timeEndPeriod")]
    private static partial uint TimeEndPeriod(uint period);

    public static IDisposable? Acquire()
    {
        if (!OperatingSystem.IsWindows())
        {
            return null;
        }

        TimeBeginPeriod(1);
        return new Lease();
    }

    private sealed class Lease : IDisposable
    {
        public void Dispose() => TimeEndPeriod(1);
    }
}
