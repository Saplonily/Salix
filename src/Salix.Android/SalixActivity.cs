using System.Runtime.Versioning;
using Android.App;
using Android.OS;
using Android.Window;
using Salix.IO;

namespace Salix.Android;

/// <summary>Activity that dedicates its content view to one game host.</summary>
public abstract class SalixActivity : Activity
{
    private AndroidGameHost? _host;
    private BackCallback? _backCallback;

    [SupportedOSPlatform("android33.0")]
    private sealed class BackCallback : Java.Lang.Object, IOnBackInvokedCallback
    {
        private readonly AndroidGameHost _host;

        public BackCallback(AndroidGameHost host) => _host = host;

        public void OnBackInvoked() => _host.TryHandleBack();
    }

    /// <summary>Reads packaged assets under the application's content root.</summary>
    protected IBlobSource<string> CreateAssetSource(string contentRoot = "Content")
        => new AndroidAssetBlobSource(Assets!, contentRoot);

    /// <summary>Creates persistent storage in the application's private files directory.</summary>
    protected IStorage CreateUserStorage()
        => new FileSystemStorage(FilesDir?.AbsolutePath ?? throw new IOException(SR.StorageUnavailable));

    /// <summary>Creates private cache storage whose contents Android may evict.</summary>
    protected IStorage CreateCacheStorage()
        => new FileSystemStorage(CacheDir?.AbsolutePath ?? throw new IOException(SR.StorageUnavailable));

    /// <summary>Creates a fresh game on the game thread, including after EGL context loss.</summary>
    protected abstract Game CreateGame();

    /// <summary>Configures the game's window, graphics and loop options on the game thread.</summary>
    protected virtual void Configure(SalixApplicationBuilder builder) { }

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        _host = new AndroidGameHost(this, CreateGame, Configure);
        _host.Exited += (_, _) => Finish();
        if (OperatingSystem.IsAndroidVersionAtLeast(33))
        {
            _backCallback = new BackCallback(_host);
            _host.CanHandleBackChanged += UpdateBackCallback;
        }
        SetContentView(_host.View);
        _host.View.RequestFocus();
    }

    [SupportedOSPlatform("android33.0")]
    private void UpdateBackCallback(object? sender, EventArgs args)
    {
        if (_host!.CanHandleBack)
            OnBackInvokedDispatcher.RegisterOnBackInvokedCallback(IOnBackInvokedDispatcher.PriorityDefault, _backCallback!);
        else
            OnBackInvokedDispatcher.UnregisterOnBackInvokedCallback(_backCallback!);
    }

    [ObsoletedOSPlatform("android33.0", "Use OnBackInvokedDispatcher instead.")]
    public override void OnBackPressed()
    {
        if (_host?.TryHandleBack() != true) base.OnBackPressed();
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
            if (OperatingSystem.IsAndroidVersionAtLeast(33)) _backCallback?.Dispose();
        }
        finally
        {
            base.OnDestroy();
        }
    }
}
