using System.Diagnostics;

namespace Salix.Sample.Hosting;

internal static class Program
{
    private static readonly TimeSpan SuspendDuration = TimeSpan.FromSeconds(1.5);

    public static void Main()
    {
        using SalixApplication application = SalixDesktop.CreateBuilder()
            .ConfigureWindow(window =>
            {
                window.Title = "Salix · Hosting Lab";
                window.Width = HostingShowcase.Width;
                window.Height = HostingShowcase.Height;
            })
            .ConfigureGraphics(graphics => graphics.VerticalSync = VerticalSyncMode.Off)
            .ConfigureLoop(loop =>
            {
                loop.FixedUpdateRate = 60.0;
                loop.TargetFrameRate = 60.0;
            })
            .Build();

        HostingShowcase game = new();
        application.Start(game);

        using DesktopFramePacer pacer = new();
        long previous = Stopwatch.GetTimestamp();
        while (true)
        {
            long now = Stopwatch.GetTimestamp();
            double deltaSeconds = (now - previous) / (double)Stopwatch.Frequency;
            previous = now;

            if (!application.Tick(deltaSeconds))
            {
                break;
            }

            if (game.SuspendRequested)
            {
                application.Suspend();
                Thread.Sleep(SuspendDuration);
                application.Resume();
                previous = Stopwatch.GetTimestamp();
            }
            else if (application.IsWindowPaused)
            {
                Thread.Sleep(16);
            }
            else
            {
                pacer.WaitForNextFrame(now, application.FrameRateLimit);
            }
        }
    }
}
