using Android.App;
using Android.Content.PM;
using Salix.Android;

namespace Salix.Sample.HelloQuad.Android;

[Activity(Name = "io.github.saplonily.salix.helloquad.MainActivity", MainLauncher = true, Exported = true,
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize |
        ConfigChanges.SmallestScreenSize | ConfigChanges.ScreenLayout)]
public sealed class MainActivity : SalixActivity
{
    protected override Game CreateGame() => new RotatingQuadApplication();

    protected override void Configure(SalixApplicationBuilder builder)
    {
        builder.ConfigureLoop(loop =>
        {
            loop.FixedUpdateRate = 60;
            loop.TargetFrameRate = 120;
        });
    }
}
