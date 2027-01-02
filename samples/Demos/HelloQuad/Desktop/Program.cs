namespace Salix.Sample.HelloQuad;

internal static class Program
{
    public static void Main()
    {
        using SalixApplication application = SalixDesktop.CreateBuilder()
            .ConfigureWindow(window =>
            {
                window.Title = "Salix · Hello Quad";
                window.Width = RotatingQuadApplication.DesignWidth;
                window.Height = RotatingQuadApplication.DesignHeight;
            })
            .ConfigureGraphics(graphics =>
            {
                graphics.VerticalSync = VerticalSyncMode.On;
            })
            .ConfigureLoop(loop =>
            {
                loop.FixedUpdateRate = 60.0;
                loop.TargetFrameRate = 120;
            })
            .Build();

        application.Run(new RotatingQuadApplication());
    }
}
