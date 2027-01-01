using Android.Views;

namespace Salix.Platform.Android;

/// <summary>Maps hardware keyboard keys without consuming Android system navigation keys.</summary>
public static class AndroidKeyboard
{
    public static KeyCode Translate(Keycode key) => key switch
    {
        >= Keycode.A and <= Keycode.Z => KeyCode.A + (key - Keycode.A),
        >= Keycode.Num0 and <= Keycode.Num9 => KeyCode.Digit0 + (key - Keycode.Num0),
        >= Keycode.Numpad0 and <= Keycode.Numpad9 => KeyCode.NumPad0 + (key - Keycode.Numpad0),
        >= Keycode.F1 and <= Keycode.F12 => KeyCode.F1 + (key - Keycode.F1),
        Keycode.Del => KeyCode.Back,
        Keycode.ForwardDel => KeyCode.Delete,
        Keycode.Tab => KeyCode.Tab,
        Keycode.Enter or Keycode.NumpadEnter => KeyCode.Enter,
        Keycode.Escape => KeyCode.Escape,
        Keycode.Space => KeyCode.Space,
        Keycode.Insert => KeyCode.Insert,
        Keycode.MoveHome => KeyCode.Home,
        Keycode.MoveEnd => KeyCode.End,
        Keycode.PageUp => KeyCode.PageUp,
        Keycode.PageDown => KeyCode.PageDown,
        Keycode.DpadLeft => KeyCode.Left,
        Keycode.DpadRight => KeyCode.Right,
        Keycode.DpadUp => KeyCode.Up,
        Keycode.DpadDown => KeyCode.Down,
        Keycode.ShiftLeft => KeyCode.LeftShift,
        Keycode.ShiftRight => KeyCode.RightShift,
        Keycode.CtrlLeft => KeyCode.LeftControl,
        Keycode.CtrlRight => KeyCode.RightControl,
        Keycode.AltLeft => KeyCode.LeftAlt,
        Keycode.AltRight => KeyCode.RightAlt,
        Keycode.MetaLeft => KeyCode.LeftWindows,
        Keycode.MetaRight => KeyCode.RightWindows,
        Keycode.CapsLock => KeyCode.CapsLock,
        Keycode.NumLock => KeyCode.NumLock,
        Keycode.ScrollLock => KeyCode.ScrollLock,
        Keycode.Break => KeyCode.Pause,
        Keycode.Sysrq => KeyCode.PrintScreen,
        Keycode.NumpadAdd => KeyCode.Add,
        Keycode.NumpadSubtract => KeyCode.Subtract,
        Keycode.NumpadMultiply => KeyCode.Multiply,
        Keycode.NumpadDivide => KeyCode.Divide,
        Keycode.NumpadDot => KeyCode.Decimal,
        Keycode.NumpadComma => KeyCode.Separator,
        Keycode.Apostrophe => KeyCode.Quote,
        Keycode.Backslash => KeyCode.Backslash,
        Keycode.Comma => KeyCode.Comma,
        Keycode.Equals or Keycode.Plus => KeyCode.Plus,
        Keycode.Grave => KeyCode.Tilde,
        Keycode.LeftBracket => KeyCode.LeftBracket,
        Keycode.Minus => KeyCode.Minus,
        Keycode.Period => KeyCode.Period,
        Keycode.RightBracket => KeyCode.RightBracket,
        Keycode.Semicolon => KeyCode.Semicolon,
        Keycode.Slash => KeyCode.Slash,
        _ => KeyCode.Unknown
    };
}
