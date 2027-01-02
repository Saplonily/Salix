namespace Salix.Platform.Win32;

/// <summary>Maps Win32 virtual-key codes to <see cref="KeyCode"/>.</summary>
internal static class Win32KeyMap
{
    /// <summary>Maps a virtual-key code; undefined keys return <see cref="KeyCode.Unknown"/>.</summary>
    public static KeyCode Map(uint virtualKey) => virtualKey switch
    {
        0x08 => KeyCode.Back,
        0x09 => KeyCode.Tab,
        0x0D => KeyCode.Enter,
        0x10 => KeyCode.Shift,
        0x11 => KeyCode.Control,
        0x12 => KeyCode.Alt,
        0x13 => KeyCode.Pause,
        0x14 => KeyCode.CapsLock,
        0x1B => KeyCode.Escape,
        0x20 => KeyCode.Space,
        >= 0x21 and <= 0x28 => (KeyCode)virtualKey,
        0x2C => KeyCode.PrintScreen,
        0x2D => KeyCode.Insert,
        0x2E => KeyCode.Delete,
        >= 0x30 and <= 0x39 => (KeyCode)virtualKey,
        >= 0x41 and <= 0x5A => (KeyCode)virtualKey,
        >= 0x5B and <= 0x5D => (KeyCode)virtualKey,
        >= 0x60 and <= 0x6F => (KeyCode)virtualKey,
        >= 0x70 and <= 0x87 => (KeyCode)virtualKey,
        0x90 => KeyCode.NumLock,
        0x91 => KeyCode.ScrollLock,
        >= 0xA0 and <= 0xA5 => (KeyCode)virtualKey,
        >= 0xBA and <= 0xC0 => (KeyCode)virtualKey,
        >= 0xDB and <= 0xDE => (KeyCode)virtualKey,
        _ => KeyCode.Unknown
    };
}
