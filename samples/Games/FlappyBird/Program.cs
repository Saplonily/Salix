namespace Salix.Sample.FlappyBird;

internal static class Program
{
    public static void Main()
    {
        using SalixApplication application = SalixDesktop.CreateBuilder()
            .ConfigureWindow(window =>
            {
                window.Title = "Salix · Flappy Bird";
                window.Width = 480;
                window.Height = 720;
                window.Resizable = true;
            })
            .ConfigureGraphics(graphics =>
            {
                graphics.VerticalSync = VerticalSyncMode.On;
            })
            .ConfigureLoop(loop =>
            {
                loop.FixedUpdateRate = 60.0;
            })
            .Build();

        application.Run(new FlappyBirdGame());
    }
}
