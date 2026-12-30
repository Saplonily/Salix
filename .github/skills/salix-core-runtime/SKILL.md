---
name: salix-core-runtime
description: Use for changes under src/Salix involving application hosting, lifecycle callbacks, frame timing, input, backend SPI, RenderingDevice, graphics wrappers, or core resource contracts. For scene scheduling and input dispatch, use salix-ec.
---

# Salix core runtime

## Module ownership

The `Salix` assembly contains the application host, backend interfaces, portable window and input contracts, low-level graphics API, and shared value types. It deliberately does not own file I/O, image decoding, asset manifests, scene management, UI, physics, or high-level sprite/font APIs.

Important entry points are:

- `SalixApplicationBuilder` configures `WindowOptions`, `GraphicsOptions`, and `LoopOptions`, then builds an application with the two configured backend instances.
- `SalixApplication` owns one run session, the platform backend, window, graphics backend, `RenderingDevice`, `Input`, and the main loop.
- `IGameApplication` receives `OnLoad`, `OnFixedUpdate`, `OnUpdate`, `OnRender`, `OnResize`, and `OnUnload` callbacks.
- `SalixContext` exposes the host-owned `IPlatformWindow`, `RenderingDevice`, and `Input` to the game.
- `SalixDesktop.CreateBuilder()` in `src/Salix.Desktop/SalixDesktop.cs` configures desktop backends outside the core.

## Lifecycle and teardown

The successful order is platform initialization, window creation, graphics initialization, context creation, `OnLoad`, optional `window.Show`, frame processing, `OnUnload`, graphics disposal, window disposal, and platform disposal. `OnUnload` runs when initialization reached a usable context, including after a game callback failure. Teardown must be idempotent, and an exception from the main loop must remain the propagated exception if unload also fails.

`SalixApplication.Run` is synchronous and accepts a non-null `IGameApplication`. A run session owns the game thread; do not introduce concurrent callback execution or a second application-owned presentation loop. `Dispose` is safe to call repeatedly after a run.

## Frame loop semantics

Each iteration begins with `Input.BeginFrame`, pumps non-blocking platform events, exits for a close request or `SalixContext.ExitRequested`, applies the last valid pending resize, computes a monotonic `Stopwatch` delta, and clamps it to `LoopOptions.MaximumDeltaTime`. Minimized windows and `UnfocusedThrottleMode.PauseLoop` sleep and skip simulation/rendering for that iteration.

`FixedUpdateRate` defaults to zero. When positive, the accumulator runs up to `MaximumFixedStepsPerFrame` calls to `OnFixedUpdate`. Each fixed callback receives the fixed delta and the simulation total after the preceding step. Remaining excess accumulator is reduced when the cap is reached to avoid an unbounded catch-up spiral. `OnUpdate` and `OnRender` receive the real frame delta; `FrameTime.InterpolationAlpha` is meaningful for render interpolation. When fixed updates are disabled, total time advances by the real delta.

Rendering occurs only when the window client dimensions are positive. A rendered frame is presented through `IGraphicsBackend.Present`; game code must never call a second swapchain or presentation API. `TargetFrameRate` is a CPU pacing limit and is separate from graphics `VerticalSync`.

## Input and resize boundaries

Platform events are translated through `IPlatformEventSink`. `SalixContext.Input` exposes the raw frame input; `FrameInput` and `FixedInput` are borrowed `InputContext` views, not historical snapshots. `FixedInput` is empty when fixed updates are disabled. Otherwise its transient input accumulates across frames without a fixed step and clears after each step; later steps in the same frame retain held state and pointer position, not the first step's edges. `DiscardPendingFixedInput()` clears only the fixed window's transients.

A press and release in the same window produce both edges. `InputContext.Events` retains platform delivery order and event-time positions, including repeated events not distinguishable through edge flags. `Transformed` maps points with the full transform and motion deltas with its linear part. The default origin is the top-left in physical pixels. Generic Shift, Control, and Alt state reflects either side key. Losing focus clears held and edge state without synthesizing releases.

`SalixApplication` keeps the last positive resize received during an event-pump interval. It calls `ResizeBackbuffer` once, then `OnResize`; intermediate resize events are not rendered. `IPlatformWindow.ClientWidth` and `ClientHeight` are physical client pixels, while `DpiScale` is informational and must not replace the actual dimensions.

## Graphics facade and ownership

`RenderingDevice` forwards resource creation, updates, DrawList recording, framebuffer operations, and backbuffer capture to `IRenderingDeviceBackend`. `ResourceId` is opaque. `GraphicsResource` wrappers hold a device and handle, release the handle exactly once, become disposed before release, and invalidate their handle after disposal. Preserve this behavior when adding wrappers.

DrawList commands execute immediately in call order. A list must be ended before `CaptureBackbuffer`; capture is before `Present`, and DirectX flip-model presentation changes which backbuffer is current. Resources used by a draw list must remain alive for the backend's required operation lifetime.

## Backend selection and AOT

`SalixApplicationBuilder.Create()` has no defaults; `Build()` requires both `UsePlatform(IPlatformBackend)` and `UseGraphics(IGraphicsBackend)`. Desktop selection uses `SALIX_HEADLESS=1` for both Dummy backends, otherwise Win32 with DirectX11 or OpenGL33 on Windows and Linux with OpenGL33 on Linux. Keep concrete constructors inside the appropriate `OperatingSystem` branches for trimming and Native AOT. Do not add assembly discovery or environment policy to the core.

## Change checklist

1. Read `docs\arch\core.md`, `docs\guide\lifecycle-and-loop.md`, and `docs\guide\input.md`.
2. Inspect the interface, every concrete implementation, fake backends, and focused tests before changing behavior.
3. Keep public exceptions routed through the assembly `SR` resource accessors (`{RootNamespace}.Properties.Resources`; never set `LogicalName` on `.resx`).
4. Keep platform, graphics, resource, and rendering responsibilities in their owning assemblies.
5. Run the smallest affected test project; expand to graphics tests when native behavior or image output changes.

```powershell
dotnet test --project tests\Salix.Tests
```
