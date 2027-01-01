using Android.App;
using Android.Content.PM;
using Salix.Android;

namespace Salix.Sample2048.Android;

[Activity(Name = "io.github.saplonily.salix.puzzle2048.MainActivity", MainLauncher = true, Exported = true,
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize |
        ConfigChanges.SmallestScreenSize | ConfigChanges.ScreenLayout)]
public sealed class MainActivity : SalixActivity
{
    protected override Game CreateGame() => new PuzzleGame(CreateAssetSource());
}
