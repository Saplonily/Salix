using Android.App;
using Android.OS;
using Salix.IO;

namespace Salix.Android;

/// <summary>Activity that dedicates its content view to one game host.</summary>
public abstract class SalixActivity : Activity
{
    private AndroidGameHost? _host;

    /// <summary>Reads packaged assets under the application's content root.</summary>
    protected IBlobSource<string> CreateAssetSource(string contentRoot = "Content")
        => new AndroidAssetBlobSource(Assets!, contentRoot);

    /// <summary>Creates a fresh game on the game thread, including after EGL context loss.</summary>
    protected abstract Game CreateGame();

    /// <summary>Configures the game's window, graphics and loop options on the game thread.</summary>
    protected virtual void Configure(SalixApplicationBuilder builder) { }

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        _host = new AndroidGameHost(this, CreateGame, Configure);
        _host.Exited += (_, _) => Finish();
        SetContentView(_host.View);
        _host.View.RequestFocus();
    }

    protected override void OnResume()
    {
        base.OnResume();
        _host!.Resume();
    }

    protected override void OnPause()
    {
        _host!.Pause();
        base.OnPause();
    }

    protected override void OnDestroy()
    {
        try
        {
            _host?.Dispose();
            _host = null;
        }
        finally
        {
            base.OnDestroy();
        }
    }
}
