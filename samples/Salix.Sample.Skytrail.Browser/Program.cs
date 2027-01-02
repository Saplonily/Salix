using Salix.Browser;
using Salix.Graphics.WebGL2;
using Salix.IO;
using Salix.Sample.Skytrail;

[assembly: System.Runtime.Versioning.SupportedOSPlatform("browser")]

EmbeddedResourceBlobSource assets = new(typeof(Program).Assembly, "Content/");
SkytrailGame game = new(assets, touchControls: args.Contains("--touch"));
WebGL2GraphicsBackend graphics = await WebGL2GraphicsBackend.CreateAsync();
await SalixBrowser.RunAsync("game", game, builder => builder
    .UseGraphics(graphics)
    .ConfigureWindow(window => window.Title = "Salix · Skytrail")
    .ConfigureLoop(loop => loop.FixedUpdateRate = SkytrailGame.FixedRate));
