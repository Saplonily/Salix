namespace Salix;

public enum InputEventKind : byte
{
    Key,
    TextInput,
    MouseMove,
    MouseMoveRelative,
    MouseButton,
    MouseWheel,
    TouchDown,
    TouchMove,
    TouchUp,
    TouchCancel,
    MouseButtonCancel
}

