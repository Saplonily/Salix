namespace Salix.Platform.Browser;

internal static class BrowserInput
{
    // Shared with salix-platform.js: kind, DOMHighResTimeStamp, code, x, y, value.
    internal const int Stride = 6;
    private enum Kind { Focus, Key, Text, MouseMove, Button, ButtonCancel, Wheel, Finger, Pen, Eraser, Move, Up, Cancel }

    internal static void Dispatch(ReadOnlySpan<double> events, IPlatformEventSink sink, double origin)
    {
        while (!events.IsEmpty)
        {
            Kind kind = (Kind)(int)events[0];
            double time = origin + events[1] * 0.001;
            int code = (int)events[2];
            float x = (float)events[3];
            float y = (float)events[4];
            float value = (float)events[5];
            switch (kind)
            {
            case Kind.Focus: sink.OnWindowFocusChanged(code != 0); break;
            case Kind.Key: sink.OnKeyEvent((KeyCode)code, value != 0, value == 2, time); break;
            case Kind.Text: sink.OnTextInput((uint)code, time); break;
            case Kind.MouseMove: sink.OnMouseMove(x, y, time); break;
            case Kind.Button: sink.OnMouseButton((MouseButton)code, value != 0, time); break;
            case Kind.ButtonCancel: sink.OnMouseButtonCancel((MouseButton)code, time); break;
            case Kind.Wheel: sink.OnMouseWheel(x, y, time); break;
            case Kind.Finger or Kind.Pen or Kind.Eraser:
                TouchTool tool = kind switch
                {
                    Kind.Finger => TouchTool.Finger,
                    Kind.Pen => TouchTool.Stylus,
                    _ => TouchTool.Eraser
                };
                sink.OnTouchDown(code, x, y, tool, value, time);
                break;
            case Kind.Move: sink.OnTouchMove(code, x, y, value, time); break;
            case Kind.Up: sink.OnTouchUp(code, x, y, value, time); break;
            case Kind.Cancel: sink.OnTouchCancel(code, time); break;
            }
            events = events[Stride..];
        }
    }
}
