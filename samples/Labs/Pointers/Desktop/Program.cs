using Salix.IO;

namespace Salix.Sample.Pointers.Desktop;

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
                window.Title = "Salix · Pointer Lab";
                window.Width = 1152;
                window.Height = 720;
                window.Resizable = true;
            })
            .ConfigureLoop(loop => loop.FixedUpdateRate = PointerLab.FixedRate)
            .ConfigureGraphics(graphics => graphics.VerticalSync = VerticalSyncMode.On)
            .Build();
        application.Run(new PointerLab(assets));
    }
}
