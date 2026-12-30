namespace Salix;

/// <summary>Native window identity exposed by the platform backend. Under Win32, <see cref="WindowHandle"/> is the HWND and <see cref="DisplayHandle"/> is the HINSTANCE.</summary>
public readonly record struct NativeWindowHandle(
    NativePlatformKind Kind,
    nint WindowHandle,
    nint DisplayHandle
);
