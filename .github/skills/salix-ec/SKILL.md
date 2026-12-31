---
name: salix-ec
description: Use for Salix.EC, Salix.EC.2D scene and drawing infrastructure, or EC modeling in samples, including ECGame, Scene, entities and components, lifecycle, Tracker queries, update scheduling, input dispatch, and 2D scene drawing. For colliders and spatial queries, use salix-collision2d.
---

# Salix entity-component runtime

## Ownership and modeling

- `Salix.EC` depends only on `Salix`. `Salix.EC.2D` adds 2D drawing and collision integration in the same `Salix.EC` namespace; `Scene` itself is dimension-agnostic. The host still owns timing, window, GPU device, and presentation.
- Start with entities for world objects with their own identity, state, and behavior. Extract components for capabilities that need independent composition, enablement, or queries. Components can own game logic when it belongs to that capability; avoid generic entities whose one component is the entire game object.
- An `Entity` or `SceneComponent` belongs to a scene; a `Component` belongs to an entity and stays attached when that entity leaves the scene. Validate owner constraints before attachment or queueing, not inside attachment callbacks.

## Scheduling and input

- `ECGame` derives from `Game` and owns one active scene. Override `LoadScene()` to return the initial scene and `UnloadContent()` to release shared resources after scene cleanup. `ChangeScene` switches on the next frame's first update entry, even without rendering; the old scene ends permanently. Preserve fixed-input isolation across the transition, without discarding newly pumped events or held state.
- The host supplies the clock, the scene chooses when to schedule, and members implement only `Update` or `IUpdate`. `Scene.OnUpdate` defaults to `UpdateMembers`; `OnFixedUpdate` defaults to no member scheduling. Moving members to the fixed step requires enabling it in the host and overriding `OnUpdate` without calling its default scheduler.
- `UpdateMembers` runs active scene components, then active entities, in their respective registration order. `UpdateOnly` selects entities by label mask. `Entity.Update` runs active attached components; overrides choose whether and when to call `base.Update`. `UpdateContext.Scaled` changes the forwarded step size, not the schedule or input window.
- `UpdateContext.Input` borrows the host window for the current phase (`FrameInput` or `FixedInput`). A scene explicitly calls `DispatchInput` to broadcast ordered events to active `IInputHandler` members in registration order. A regular component also requires an active owner. Broadcasting is `void`, does not consume events, and is not part of `UpdateMembers`.

## Changes, queries, and drawing

- Scene member changes during updates are deferred to the current callback's commit boundary, even if it never schedules members. During commit, `Added` and `Removed` run before the batch's `Awake`; changes requested from those callbacks enter a later batch. Drawing and final cleanup do not allow structural changes. Initialize renderable state before the first draw; an update is not guaranteed first.
- `Tracker` builds typed indexes on demand, including base types and interfaces. Cache the live `QueryView<T>` if useful, not its enumerator. Normal type queries follow registration order and do not filter by `Active`, `Visible`, or `Collidable`; preserve reference identity on removal.
- `Scene.Draw2D` draws the selected channel through the caller's `Canvas2D`; its ordered index is separate from update and type query order. `Entity2D.Position` does not implicitly translate the canvas. Keep `Active`, `Visible`, and collision participation independent.

## Changes and validation

Read `docs\arch\ec.md` and `docs\modules\ec.md`. See `samples\Salix.Sample.Skytrail` and `samples\Salix.Sample.FlappyBird` for entity-first modeling and scene-owned scheduling. For lifecycle or scheduling changes, test observable callback order, mutation boundaries, and input delivery without depending on Tracker internals.

```powershell
dotnet test --project tests\Salix.Tests --filter 'FullyQualifiedName~ECTests'
```
