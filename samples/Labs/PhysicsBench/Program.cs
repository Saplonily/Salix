namespace Salix.Sample.PhysicsBench;

internal static class Program
{
    public static int Main(string[] args)
    {
        int bodyCount = 10_000;
        if (args.Length != 0 && (args.Length != 2 || args[0] != "--bodies" ||
            !int.TryParse(args[1], out bodyCount) || PhysicsShowcase.FindPreset(bodyCount) < 0))
        {
            Console.Error.WriteLine("Usage: Salix.Sample.PhysicsBench [--bodies 1000|5000|10000|25000|50000|100000]");
            return 2;
        }

        using SalixApplication application = SalixDesktop.CreateBuilder()
            .ConfigureWindow(window =>
            {
                window.Title = "Salix - Physics Bench";
                window.Width = PhysicsShowcase.Width;
                window.Height = PhysicsShowcase.Height;
            })
            .ConfigureGraphics(graphics => graphics.VerticalSync = VerticalSyncMode.Off)
            .ConfigureLoop(loop => loop.FixedUpdateRate = PhysicsShowcase.FixedRate)
            .Build();

        application.Run(new PhysicsShowcase(bodyCount));
        return 0;
    }
}
