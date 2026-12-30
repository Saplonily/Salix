namespace Salix.Sample.Text;

internal static class Program
{
    public static void Main()
    {
        using SalixApplication application = SalixDesktop.CreateBuilder()
            .ConfigureWindow(window =>
            {
                window.Title = "Salix · Bitmap Text";
                window.Width = TextApplication.DesignWidth;
                window.Height = TextApplication.DesignHeight;
                window.Resizable = true;
            })
            .ConfigureGraphics(graphics => graphics.VerticalSync = VerticalSyncMode.On)
            .Build();

        application.Run(new TextApplication());
    }
}
