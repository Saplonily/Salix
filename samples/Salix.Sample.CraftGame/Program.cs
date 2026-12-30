using Salix.Resource;

namespace Salix.Sample.CraftGame;

internal static class Program
{
    public static void Main(string[] args)
    {
        if (args is ["--font-license"])
        {
            var assets = new EmbeddedResourceBlobSource(typeof(Program).Assembly, "Content/");
            using StreamReader license = new(assets.OpenRead("SalixSampleSans.OFL.txt"));
            Console.Write(license.ReadToEnd());
            return;
        }

        using SalixApplication application = SalixDesktop.CreateBuilder()
            .ConfigureWindow(window =>
            {
                window.Title = "CraftGame";
                window.Width = 960;
                window.Height = 600;
                window.Resizable = true;
            })
            .ConfigureLoop(loop => loop.FixedUpdateRate = 120)
            .Build();

        // WSLg's XWayland display can accept cursor-mode requests without locking the host pointer.
        bool keyboardLook = Array.IndexOf(args, "--mouse-look") < 0 &&
            (Array.IndexOf(args, "--keyboard-look") >= 0 || IsWslgDisplay());
        application.Run(new CraftGame(keyboardLook));
    }

    private static bool IsWslgDisplay() => OperatingSystem.IsLinux()
        && (Environment.GetEnvironmentVariable("DISPLAY") is ":0" or ":0.0")
        && File.Exists("/mnt/wslg/versions.txt");
}
