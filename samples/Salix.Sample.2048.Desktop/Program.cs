using Salix.IO;

namespace Salix.Sample2048;

internal static class Program
{
    public static void Main(string[] args)
    {
        EmbeddedResourceBlobSource assets = new(typeof(Program).Assembly, "Content/");
        if (args is ["--font-license"])
        {
            using StreamReader license = new(assets.OpenRead("SalixSampleSans.OFL.txt"));
            Console.Write(license.ReadToEnd());
            return;
        }

        using SalixApplication application = SalixDesktop.CreateBuilder()
            .ConfigureWindow(window =>
            {
                window.Title = "Salix · 2048";
                (window.Width, window.Height) = PuzzleGame.DefaultWindowSize;
                window.Resizable = true;
            })
            .ConfigureGraphics(graphics => graphics.VerticalSync = VerticalSyncMode.On)
            .Build();

        application.Run(new PuzzleGame(assets));
    }
}
