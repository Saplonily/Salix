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
        using (TimerResolution.Acquire())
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

                double limit = application.FrameRateLimit;
                if (limit > 0.0)
                {
                    WaitUntil(now + (long)(Stopwatch.Frequency / limit));
                }
            }
        }
    }

    /// <summary>Hybrid wait: a coarse sleep first, then spinning during the last two milliseconds, balancing accuracy and CPU usage.</summary>
    private static void WaitUntil(long targetTicks)
    {
        while (true)
        {
            long nowTicks = Stopwatch.GetTimestamp();
            if (nowTicks >= targetTicks)
            {
                return;
            }

            double remainingMilliseconds = (targetTicks - nowTicks) * 1000.0 / Stopwatch.Frequency;
            if (remainingMilliseconds > 2.0)
            {
                Thread.Sleep((int)(remainingMilliseconds - 1.5));
            }
            else
            {
                Thread.SpinWait(1);
            }
        }
    }
}
