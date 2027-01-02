using Android.App;
using Android.Content.PM;
using Salix.Android;

namespace Salix.Sample.Gameplay.Android;

[Activity(Name = "io.github.saplonily.salix.gameplay.MainActivity", MainLauncher = true, Exported = true,
    ScreenOrientation = ScreenOrientation.Portrait,
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize |
        ConfigChanges.SmallestScreenSize | ConfigChanges.ScreenLayout)]
public sealed class MainActivity : SalixActivity
{
    protected override Game CreateGame() => new Salix.Sample.Gameplay.MotionLab(CreateAssetSource());
}
