using Salix.Resource;

namespace Salix.Sample2048;

internal static class Program
{
    public static void Main(string[] args)
    {
        if (args is ["--font-license"])
        {
            EmbeddedResourceBlobSource assets = new(typeof(Program).Assembly, PuzzleGame.AssetPrefix);
            using StreamReader license = new(assets.OpenRead("SalixSampleSans.OFL.txt"));
            Console.Write(license.ReadToEnd());
            return;
        }

        using SalixApplication application = SalixDesktop.CreateBuilder()
            .ConfigureWindow(window =>
            {
                window.Title = "Salix · 2048";
                window.Width = (int)(GameView.DesignWidth * GameView.DefaultScale);
                window.Height = (int)(GameView.DesignHeight * GameView.DefaultScale);
                window.Resizable = true;
            })
            .ConfigureGraphics(graphics => graphics.VerticalSync = VerticalSyncMode.On)
            .Build();

        application.Run(new PuzzleGame());
    }
}
