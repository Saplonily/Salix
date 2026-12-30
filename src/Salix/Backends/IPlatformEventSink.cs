namespace Salix;

/// <summary>Host-side receiver for platform messages, implemented by <see cref="SalixApplication"/> to drive the input state machine.</summary>
public interface IPlatformEventSink
{
    void OnWindowResized(int width, int height);

    void OnWindowFocusChanged(bool focused);

    void OnWindowMinimized(bool minimized);

    void OnWindowClosing();

    void OnKeyEvent(KeyCode key, bool isDown, bool isRepeat);

    void OnTextInput(uint utf32CodePoint);

    void OnMouseMove(float x, float y);

    /// <summary>Relative mouse motion in the platform's motion units, reported while the cursor is captured.</summary>
    void OnMouseMoveRelative(float deltaX, float deltaY);

    void OnMouseButton(MouseButton button, bool isDown);

    void OnMouseWheel(float deltaX, float deltaY);
}

