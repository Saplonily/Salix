namespace Salix;

/// <summary>Host-side receiver for platform messages, implemented by <see cref="SalixApplication"/> to drive the input state machine.</summary>
/// <remarks>Supply sample times in seconds on the <see cref="System.Diagnostics.Stopwatch.GetTimestamp"/> clock, or omit them to use receipt time. Delivery order is authoritative.</remarks>
public interface IPlatformEventSink
{
    void OnWindowResized(int width, int height);

    void OnWindowFocusChanged(bool focused);

    void OnWindowMinimized(bool minimized);

    void OnWindowClosing();

    void OnKeyEvent(KeyCode key, bool isDown, bool isRepeat, double? timestampSeconds = null);

    void OnTextInput(uint utf32CodePoint, double? timestampSeconds = null);

    void OnMouseMove(float x, float y, double? timestampSeconds = null);

    /// <summary>Relative mouse motion in the platform's motion units, reported while the cursor is captured.</summary>
    void OnMouseMoveRelative(float deltaX, float deltaY, double? timestampSeconds = null);

    void OnMouseButton(MouseButton button, bool isDown, double? timestampSeconds = null);

    /// <summary>Abandons a held button after involuntary capture loss, without a normal release.</summary>
    void OnMouseButtonCancel(MouseButton button, double? timestampSeconds = null);

    void OnMouseWheel(float deltaX, float deltaY, double? timestampSeconds = null);

    /// <summary>Starts a contact with a unique active ID and client pixel coordinates.</summary>
    void OnTouchDown(int id, float x, float y, TouchTool tool = TouchTool.Unknown, float? pressure = null, double? timestampSeconds = null);

    void OnTouchMove(int id, float x, float y, float? pressure = null, double? timestampSeconds = null);

    void OnTouchUp(int id, float x, float y, float? pressure = null, double? timestampSeconds = null);

    /// <summary>Abandons the contact at its last known position without releasing it normally.</summary>
    void OnTouchCancel(int id, double? timestampSeconds = null);
}

