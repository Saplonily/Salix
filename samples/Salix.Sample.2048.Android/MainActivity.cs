using Android.App;
using Android.Content.PM;
using Android.OS;
using Android.Views;
using Salix.Android;

namespace Salix.Sample2048.Android;

[Activity(Name = "io.github.saplonily.salix.puzzle2048.MainActivity", MainLauncher = true, Exported = true,
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize |
        ConfigChanges.SmallestScreenSize | ConfigChanges.ScreenLayout)]
public sealed class MainActivity : SalixActivity
{
    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        if (OperatingSystem.IsAndroidVersionAtLeast(30) && !OperatingSystem.IsAndroidVersionAtLeast(35))
        {
            Window!.SetDecorFitsSystemWindows(false);
            WindowManagerLayoutParams attributes = Window.Attributes!;
            attributes.LayoutInDisplayCutoutMode = LayoutInDisplayCutoutMode.Always;
            Window.Attributes = attributes;
        }
    }

    protected override Game CreateGame() => new PuzzleGame(CreateAssetSource());
}
