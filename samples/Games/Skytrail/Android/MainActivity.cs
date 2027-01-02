using Android.App;
using Android.Content.PM;
using Salix.Android;

namespace Salix.Sample.Skytrail.Android;

[Activity(Name = "io.github.saplonily.salix.skytrail.MainActivity", MainLauncher = true, Exported = true,
    ScreenOrientation = ScreenOrientation.SensorLandscape,
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize |
        ConfigChanges.SmallestScreenSize | ConfigChanges.ScreenLayout)]
public sealed class MainActivity : SalixActivity
{
    protected override Game CreateGame() => new SkytrailGame(CreateAssetSource(), touchControls: true);

    protected override void Configure(SalixApplicationBuilder builder)
        => builder.ConfigureLoop(loop => loop.FixedUpdateRate = SkytrailGame.FixedRate);
}
