---
name: salix-platform-backends
description: Use for changes to Salix.Platform.Win32, Salix.Platform.Linux, Salix.Platform.Android, Salix.Android or Salix.Platform.Dummy, and their interaction with portable platform contracts in src/Salix/Backends.
---

# Salix platform backends

## Project boundaries

- `Salix.Platform.Win32` implements Win32 windows, message translation, DPI handling, WGL context creation, cursor capture, and native window handles. Native calls use source-generated `LibraryImport` declarations.
- `Salix.Platform.Linux` implements X11 windows, event translation, GLX context creation, cursor capture, and Linux display behavior.
- `Salix.Platform.Android` provides the Surface window, keyboard and touch queue and `IOpenGLESPlatformContext`. `Salix.Android` owns the UI bridge, game thread and frame scheduling. Copy `MotionEvent` samples including history on the UI thread and preserve pointer IDs and cancellation. Use `dotnet-android` and read `docs/arch/platform-android.md`. Only the UI thread may wait for the game thread, never the reverse. Keep EGL current for unloading after surface loss. Rebind and report even same-size replacement; only confirmed EGL context loss restarts the session.
- `Salix.Platform.Dummy` implements a virtual window and deterministic no-native-event path for headless host tests.

Each platform project references only `Salix`. Graphics projects must not reference a concrete platform project. Graphics-specific context access is a feature query on `IPlatformWindow`; OpenGL uses `IOpenGLPlatformContext`, while DirectX 11 consumes the portable `NativeWindowHandle` without importing Win32 implementation types.

## Contract and event flow

`IPlatformBackend.Initialize` must run before `CreateWindow`. `CreateWindow` receives a copy of `WindowOptions` containing title, logical requested size, resizability, visibility, and high-DPI preference. `PumpEvents(IPlatformEventSink)` must be non-blocking and must dispatch portable events on the owning host thread.

The event sink covers window resize, focus, minimize, close, key down/up, UTF-32 text input, absolute and relative mouse motion, buttons, wheel input and touch samples. Report involuntary button and touch cancellation separately from normal release. Keep OS-specific key/button/message values inside the concrete backend. Preserve repeat information at the translation boundary even though core input edges are based on the held-state transition.

`IPlatformWindow` exposes physical client dimensions, DPI scale, focus/minimized/closing state, native handle, cursor capture, title, resize, show, and feature lookup. Window mode is a standard capability: `CanChangeMode` reports support, `TrySetMode` requests a change, and `Mode` reports the observed result. Preserve windowed placement across borderless fullscreen and use normal resize events for client dimensions. A cursor-capture request is ignored while unfocused; losing focus ends capture and core input clears held state. Window operations and event pumping are host-thread operations unless the native API explicitly requires a narrower rule.

## Resize and shutdown rules

The platform reports positive physical dimensions. `SalixApplication` coalesces multiple resize events and applies only the final valid dimensions to the graphics backend before calling the game’s `OnResize`. Do not resize the graphics device directly from platform code. Shutdown order is graphics disposal, window disposal, then platform disposal; a destroyed window handle must not be reused.

Initialization and creation failures must preserve the native diagnostic and surface a `SalixBackendException` or the established platform exception. Do not silently substitute a different window implementation after a requested concrete backend has failed. Dispose paths should be safe when called after partial initialization.

## Practical implementation workflow

1. Start at the relevant concrete backend and trace into `IPlatformBackend`, `IPlatformWindow`, and `IPlatformEventSink`.
2. Keep native structures, constants, callbacks, handles, and message loops in the platform project.
3. On Linux, GLX requires choosing FBConfig/visual before creating the X11 window, so the native window is created during OpenGL context initialization; `DpiScale` is fixed to `1.0`. On Win32, `WM_CAPTURECHANGED` cancels buttons still held after involuntary capture loss. Clear the mask before voluntary `ReleaseCapture`. `WM_DPICHANGED` is not handled.
4. Use fake platform and host lifecycle tests for portable behavior; use a native sample or graphics test only for display-specific behavior.
5. Update `docs\arch\platform-win32.md` or `docs\arch\platform-linux.md` (and `docs\modules\backends.md`) when a user-visible platform limitation or capability changes.

```powershell
dotnet build src\Platforms\Salix.Platform.Win32\Salix.Platform.Win32.csproj
dotnet build src\Platforms\Salix.Platform.Linux\Salix.Platform.Linux.csproj
dotnet test --project tests\Salix.Tests
```
