using Android.Content;
using Android.Graphics;
using Android.Views;
using Salix.Platform.Android;

namespace Salix.Android;

internal sealed class GameSurfaceView : SurfaceView, ISurfaceHolderCallback
{
    private AndroidGameHost? _host;

    internal GameSurfaceView(Context context, AndroidGameHost host) : base(context)
    {
        _host = host;
        Focusable = true;
        FocusableInTouchMode = true;
        Holder!.SetFormat(Format.Rgba8888);
        Holder.AddCallback(this);
    }

    internal void Disconnect()
    {
        Holder!.RemoveCallback(this);
        _host = null;
    }

    public void SurfaceCreated(ISurfaceHolder holder) { }

    public void SurfaceChanged(ISurfaceHolder holder, Format format, int width, int height)
    {
        if (width > 0 && height > 0)
            _host?.SurfaceChanged(holder.Surface!, width, height, Resources!.DisplayMetrics!.Density);
        else
            _host?.SurfaceDestroyed();
    }

    public void SurfaceDestroyed(ISurfaceHolder holder) => _host?.SurfaceDestroyed();

    public override void OnWindowFocusChanged(bool hasWindowFocus)
    {
        base.OnWindowFocusChanged(hasWindowFocus);
        _host?.SetFocus(hasWindowFocus && HasFocus);
    }

    protected override void OnFocusChanged(bool gainFocus, FocusSearchDirection direction, Rect? previouslyFocusedRect)
    {
        base.OnFocusChanged(gainFocus, direction, previouslyFocusedRect);
        _host?.SetFocus(gainFocus && HasWindowFocus);
    }

    public override bool OnKeyDown(Keycode keyCode, KeyEvent? e)
        => HandleKey(keyCode, true, e) || base.OnKeyDown(keyCode, e);

    public override bool OnKeyUp(Keycode keyCode, KeyEvent? e)
        => HandleKey(keyCode, false, e) || base.OnKeyUp(keyCode, e);

    private bool HandleKey(Keycode code, bool down, KeyEvent? e)
    {
        KeyCode key = AndroidKeyboard.Translate(code);
        if (_host is null || key == KeyCode.Unknown) return false;
        _host.Key(key, down, e?.RepeatCount > 0, down ? e?.UnicodeChar ?? 0 : 0);
        return true;
    }
}
