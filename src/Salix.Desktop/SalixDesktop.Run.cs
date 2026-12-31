using System.Diagnostics;

namespace Salix;

public static partial class SalixDesktop
{
    /// <summary>Drives a game synchronously on the calling thread and disposes the session on exit.</summary>
    public static void Run(this SalixApplication application, Game game)
    {
        ArgumentNullException.ThrowIfNull(application);
        application.Start(game);
        using (application)
        using (DesktopFramePacer pacer = new())
        {
            long lastTicks = Stopwatch.GetTimestamp();
            while (true)
            {
                long now = Stopwatch.GetTimestamp();
                double deltaSeconds = (now - lastTicks) / (double)Stopwatch.Frequency;
                lastTicks = now;
                if (!application.Tick(deltaSeconds))
                {
                    return;
                }

                if (application.IsWindowPaused)
                {
                    Thread.Sleep(16);
                    continue;
                }

                pacer.WaitForNextFrame(now, application.FrameRateLimit);
            }
        }
    }
}
