using System.Runtime.InteropServices.JavaScript;
using Salix.Platform.Browser;

namespace Salix.Browser;

/// <summary>Drives a game on the browser main thread using the page's animation frames.</summary>
public static partial class SalixBrowser
{
    /// <summary>Runs on an existing canvas until the game exits, the page closes, or cancellation is requested.</summary>
    /// <remarks>Supply the graphics backend in <paramref name="configure"/>. The page owns the canvas and its CSS size.</remarks>
    public static async Task RunAsync(string canvasId, Game game, Action<SalixApplicationBuilder> configure,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(configure);
        using BrowserPlatformBackend platform = await BrowserPlatformBackend.CreateAsync(canvasId, cancellationToken);
        SalixApplicationBuilder builder = SalixApplicationBuilder.Create();
        configure(builder);
        using SalixApplication application = builder.UsePlatform(platform).Build();
        BrowserGameSession session = new(application, game);
        TaskCompletionSource stopped = new(TaskCreationOptions.RunContinuationsAsynchronously);
        int? request = null;
        Action<double>? frame = null;
        platform.StateChanged += StateChanged;
        try
        {
            StateChanged();
            await stopped.Task.WaitAsync(cancellationToken);
        }
        finally
        {
            platform.StateChanged -= StateChanged;
            CancelFrame();
        }

        void ScheduleFrame()
        {
            if (request is null) request = RequestAnimationFrame(frame ??= Frame);
        }

        void CancelFrame()
        {
            if (request is int id) CancelAnimationFrame(id);
            request = null;
        }

        void StateChanged()
        {
            try
            {
                session.ResetPacing();
                if (platform.CanRun)
                {
                    ScheduleFrame();
                    return;
                }

                CancelFrame();
                if (!platform.IsClosing) session.Suspend();
                if (platform.IsClosing || application.ExitRequested) stopped.TrySetResult();
            }
            catch (Exception error)
            {
                stopped.TrySetException(error);
            }
        }

        void Frame(double milliseconds)
        {
            request = null;
            try
            {
                if (!session.Frame(milliseconds)) stopped.TrySetResult();
                else ScheduleFrame();
            }
            catch (Exception error)
            {
                stopped.TrySetException(error);
            }
        }
    }

    [JSImport("globalThis.requestAnimationFrame")]
    private static partial int RequestAnimationFrame([JSMarshalAs<JSType.Function<JSType.Number>>] Action<double> callback);

    [JSImport("globalThis.cancelAnimationFrame")]
    private static partial void CancelAnimationFrame(int id);
}
