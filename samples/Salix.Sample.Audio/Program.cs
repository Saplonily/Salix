namespace Salix.Sample.Audio;

internal static class Program
{
    public static void Main()
    {
        using var application = SalixDesktop.CreateBuilder()
            .ConfigureWindow(window =>
            {
                window.Title = "Salix · Night Rain";
                window.Width = RainApplication.Width;
                window.Height = RainApplication.Height;
                window.Resizable = true;
            })
            .ConfigureGraphics(graphics => graphics.VerticalSync = VerticalSyncMode.On)
            .Build();

        application.Run(new RainApplication());
    }
}
