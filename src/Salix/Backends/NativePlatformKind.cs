namespace Salix;

/// <summary>Platform environment that owns a native window handle.</summary>
public enum NativePlatformKind
{
    Unknown = 0,
    Win32 = 1,
    X11 = 2,
    Wayland = 3,
    Cocoa = 4
}

