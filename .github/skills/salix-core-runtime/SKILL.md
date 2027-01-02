---
name: salix-core-runtime
description: Use for changes under src/Salix involving application hosting, lifecycle callbacks, frame timing, input, backend SPI, RenderingDevice, graphics wrappers, or core resource contracts. For scene scheduling and input dispatch, use salix-ec.
---

# Salix core runtime

## Module ownership

The `Salix` assembly contains the application host, backend interfaces, portable window and input contracts, low-level graphics API, and shared value types. It deliberately does not own file I/O, image decoding, asset manifests, scene management, UI, physics, or high-level sprite/font APIs.

Important entry points are:

- `SalixApplicationBuilder` configures `WindowOptions`, `GraphicsOptions`, and `LoopOptions`, then builds an application with the two configured backend instances.
- `SalixApplication` owns one run session, the platform backend, window, graphics backend, `RenderingDevice`, input and single-frame execution.
- `Game` provides optional protected callbacks: `OnLoad`, `OnFixedUpdate`, `OnUpdate`, `OnRender`, `OnResize`, `OnSuspend`, `OnResume` and `OnUnload`. Its `Context` is bound from load through unload.
- `SalixContext` exposes the host-owned window, device, input, suspension state, fixed rate and requested frame pacing. `Build()` snapshots the builder options. A running tick samples the four mutable pacing settings before pumping events; presentation and desktop pacing must use the same snapshot.
- `SalixDesktop.CreateBuilder()` in `src/Hosts/Salix.Desktop/SalixDesktop.cs` configures desktop backends outside the core.

## Lifecycle and teardown

The successful order is platform initialization, window creation, graphics initialization, context creation, `OnLoad`, optional `window.Show`, frame processing, `OnUnload`, graphics disposal, window disposal, and platform disposal. `OnUnload` runs when initialization reached a usable context, including after a game callback failure. Teardown must be idempotent, and an exception from the main loop must remain the propagated exception if unload also fails.

`SalixApplication.Start(Game)` loads once. Drive `Tick(double deltaSeconds)`, `Suspend`, `Resume` and `Dispose` serially on the starting thread, outside callbacks. Suspension clears both input windows and preserves the fixed-step remainder. Reset the driver's time baseline on resume. Exit during a frame finishes that frame and returns false from `Tick`; the driver still disposes the session. `Dispose` is idempotent. The synchronous `Run` extension in `src/Hosts/Salix.Desktop/SalixDesktop.Run.cs` supplies the desktop clock and pacing.

## Frame loop semantics

A running tick resets frame transients, pumps non-blocking platform events, checks for exit, applies the last valid pending resize, and clamps the supplied delta to `LoopOptions.MaximumDeltaTime`. `IsWindowPaused` skips simulation and rendering but keeps pumping events. Only the desktop driver sleeps or spins. Explicit suspension skips the entire tick, including the pump.

`FixedUpdateRate` defaults to zero. When positive, the accumulator runs up to `MaximumFixedStepsPerFrame` calls to `OnFixedUpdate`. Each fixed callback receives the fixed delta and the simulation total after the preceding step. Remaining excess accumulator is reduced when the cap is reached to avoid an unbounded catch-up spiral. `OnUpdate` and `OnRender` receive the real frame delta; `FrameTime.InterpolationAlpha` is meaningful for render interpolation. When fixed updates are disabled, total time advances by the real delta.

Rendering occurs only when the window client dimensions are positive. A rendered frame is presented through `IGraphicsBackend.Present`; game code must never call a second swapchain or presentation API. `TargetFrameRate` is a CPU pacing limit and is separate from graphics `VerticalSync`.

## Input and resize boundaries

Platform events are translated through `IPlatformEventSink`. `SalixContext.Input` exposes the raw frame input; `FrameInput` and `FixedInput` are borrowed `InputContext` views, not historical snapshots. `FixedInput` is empty when fixed updates are disabled. Otherwise its transient input accumulates across frames without a fixed step and clears after each step; later steps in the same frame retain held state and pointer position, not the first step's edges. `DiscardPendingFixedInput()` clears only the fixed window's transients.

A press and release in the same window produce both edges. `InputContext.Events` retains platform delivery order and event-time positions, including repeated events not distinguishable through edge flags. Timestamps use the `Stopwatch` clock in seconds, not simulation time; never sort by timestamp. `Transformed` maps points with the full transform and motion deltas with its linear part. The default origin is the top-left in physical pixels. Generic Shift, Control, and Alt state reflects either side key. Losing focus clears held and edge state without synthesizing releases.

`PointerEvents` projects absolute pointer samples with raw event indices. `PointerContacts` includes active and just-ended presses in start order; `Started` corresponds one-to-one with down events and `Ended` follows termination order. `InputContext.WindowIndex` advances on transient resets within each stream. `Salix.Actions` uses these contracts for optional slot-based pointer tracking. Allocate a `PointerContactId` once before frame/fixed dispatch. Each mouse button has a separate contact sharing one pointer; touch IDs can be reused. Transient resets retain active contacts without start indices or window deltas. Suspension and focus loss drop contacts. Do not turn cancellation into a release or synthesize mouse input from touch.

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
