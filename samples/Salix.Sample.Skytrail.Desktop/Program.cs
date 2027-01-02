using Salix.Sample.Skytrail;

namespace Salix.Sample.Skytrail.Desktop;

internal static class Program
{
    public static void Main()
    {
        using SalixApplication application = SalixDesktop.CreateBuilder()
            .ConfigureWindow(window =>
            {
                window.Title = "Salix · Skytrail";
                window.Width = 1280;
                window.Height = 720;
            })
            .ConfigureLoop(loop => loop.FixedUpdateRate = SkytrailGame.FixedRate)
            .Build();
        application.Run(new SkytrailGame(SalixDesktop.CreateAssetSource()));
    }
}
