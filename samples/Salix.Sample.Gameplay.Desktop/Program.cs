using Salix.Sample.Gameplay;

namespace Salix.Sample.Gameplay.Desktop;

internal static class Program
{
    public static void Main()
    {
        using SalixApplication application = SalixDesktop.CreateBuilder()
            .ConfigureWindow(window =>
            {
                window.Title = "Salix · Motion Lab";
                window.Width = MotionLab.Width;
                window.Height = MotionLab.Height;
            })
            .ConfigureGraphics(graphics => graphics.VerticalSync = VerticalSyncMode.On)
            .Build();
        application.Run(new MotionLab(SalixDesktop.CreateAssetSource()));
    }
}
