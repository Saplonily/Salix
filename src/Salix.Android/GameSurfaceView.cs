using System.Buffers;
using System.Diagnostics;
using Android.Content;
using Android.Graphics;
using Android.Views;
using Salix.Platform.Android;

namespace Salix.Android;

internal sealed class GameSurfaceView : SurfaceView, ISurfaceHolderCallback
{
    private AndroidGameHost? _host;
    private readonly List<int> _contacts = [];
    private bool _hasPressure;
    private readonly double _uptimeOffset = Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency - Java.Lang.JavaSystem.NanoTime() * 1e-9;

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

    public override bool OnTouchEvent(MotionEvent? e)
    {
        if (_host is null || e is null || (!e.IsFromSource(InputSourceType.Touchscreen) && !e.IsFromSource(InputSourceType.Stylus)))
            return base.OnTouchEvent(e);

        MotionEventActions action = e.ActionMasked;
        if (action == MotionEventActions.Down)
        {
            RequestFocus();
            _hasPressure = e.Device?.GetMotionRange(Axis.Pressure, e.Source) is not null;
        }
        double timestamp = _uptimeOffset + (OperatingSystem.IsAndroidVersionAtLeast(34) ? e.EventTimeNanos * 1e-9 : e.EventTime * 0.001);
        int pointers = e.PointerCount;
        int history = e.HistorySize;
        // A MotionEvent is recycled after this callback. Post only one batch of copied values, oldest sample first.
        TouchSample[] samples = ArrayPool<TouchSample>.Shared.Rent((history + 1) * pointers + _contacts.Count);
        int count = 0;
        if (action is MotionEventActions.Cancel or MotionEventActions.Down)
        {
            // Android may start a new gesture without delivering the previous gesture's last event.
            foreach (int id in _contacts)
                samples[count++] = new TouchSample { Kind = InputEventKind.TouchCancel, Id = id, Timestamp = timestamp };
            _contacts.Clear();
        }
        if (action != MotionEventActions.Cancel)
        {
            for (int h = 0; h < history; h++)
            {
                double time = _uptimeOffset + (OperatingSystem.IsAndroidVersionAtLeast(34)
                    ? e.GetHistoricalEventTimeNanos(h) * 1e-9 : e.GetHistoricalEventTime(h) * 0.001);
                for (int i = 0; i < pointers; i++)
                    samples[count++] = TouchSample.Read(e, InputEventKind.TouchMove, i, h, _hasPressure, time);
            }
        }
        int index = e.ActionIndex;
        switch (action)
        {
        case MotionEventActions.Down or MotionEventActions.PointerDown:
            _contacts.Add(e.GetPointerId(index));
            samples[count++] = TouchSample.Read(e, InputEventKind.TouchDown, index, -1, _hasPressure, timestamp);
            break;
        case MotionEventActions.Move:
            for (int i = 0; i < pointers; i++)
                samples[count++] = TouchSample.Read(e, InputEventKind.TouchMove, i, -1, _hasPressure, timestamp);
            break;
        case MotionEventActions.Up or MotionEventActions.PointerUp:
            _contacts.Remove(e.GetPointerId(index));
            bool canceled = OperatingSystem.IsAndroidVersionAtLeast(33) && ((int)e.Flags & MotionEvent.FlagCanceled) != 0;
            samples[count++] = TouchSample.Read(e, canceled ? InputEventKind.TouchCancel : InputEventKind.TouchUp,
                index, -1, _hasPressure, timestamp);
            break;
        }
        _host.Touch(samples, count);
        return true;
    }

    public override bool OnKeyDown(Keycode keyCode, KeyEvent? e)
        => HandleKey(keyCode, true, e) || base.OnKeyDown(keyCode, e);

    public override bool OnKeyUp(Keycode keyCode, KeyEvent? e)
        => HandleKey(keyCode, false, e) || base.OnKeyUp(keyCode, e);

    private bool HandleKey(Keycode code, bool down, KeyEvent? e)
    {
        KeyCode key = AndroidKeyboard.Translate(code);
        if (_host is null || key == KeyCode.Unknown) return false;
        _host.Key(key, down, e?.RepeatCount > 0, down ? e?.UnicodeChar ?? 0 : 0, _uptimeOffset + e?.EventTime * 0.001);
        return true;
    }
}
