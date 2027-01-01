using Android.Views;

namespace Salix.Android;

internal readonly struct TouchSample
{
    internal InputEventKind Kind { get; init; }
    internal int Id { get; init; }
    internal float X { get; init; }
    internal float Y { get; init; }
    internal TouchTool Tool { get; init; }
    internal float? Pressure { get; init; }
    internal double Timestamp { get; init; }

    internal static TouchSample Read(MotionEvent e, InputEventKind kind, int index, int history, bool hasPressure, double timestamp)
    {
        bool current = history < 0;
        return new TouchSample
        {
            Kind = kind,
            Id = e.GetPointerId(index),
            X = current ? e.GetX(index) : e.GetHistoricalX(index, history),
            Y = current ? e.GetY(index) : e.GetHistoricalY(index, history),
            Pressure = !hasPressure ? null : current ? e.GetPressure(index) : e.GetHistoricalPressure(index, history),
            Timestamp = timestamp,
            Tool = kind != InputEventKind.TouchDown ? TouchTool.Unknown : e.GetToolType(index) switch
            {
                MotionEventToolType.Finger => TouchTool.Finger,
                MotionEventToolType.Stylus => TouchTool.Stylus,
                MotionEventToolType.Eraser => TouchTool.Eraser,
                _ => TouchTool.Unknown
            }
        };
    }
}
