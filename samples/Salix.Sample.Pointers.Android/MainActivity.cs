using Android.App;
using Android.Content.PM;
using Salix.Android;

namespace Salix.Sample.Pointers.Android;

[Activity(Name = "io.github.saplonily.salix.pointers.MainActivity", MainLauncher = true, Exported = true,
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize |
        ConfigChanges.SmallestScreenSize | ConfigChanges.ScreenLayout)]
public sealed class MainActivity : SalixActivity
{
    protected override Game CreateGame() => new PointerLab(CreateAssetSource());

    protected override void Configure(SalixApplicationBuilder builder)
        => builder.ConfigureLoop(loop => loop.FixedUpdateRate = PointerLab.FixedRate);
}
